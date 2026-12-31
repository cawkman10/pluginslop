using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace GrabbySlappy;

// Holding the key: a hand on somebody or a slap (TouchPicker.cs), on the table, the wall, the rail under the mouse, a prop put down where it points, an elbow of yours swung.
internal sealed partial class Grabbing(Settings config, Holds holds, MouseOwner mouseOwner, HandleScreen handleScreen, HandleGhost handleGhost,
    FreeArms freeArms, ActorSettings actorSettings, Dictionary<string, RemotePlayer>.ValueCollection pairs,
    Func<float> uiScale, Func<int, string> comboLabel, Grabbing.ShowTip showTip, Perf perf, TipsyScreen tipsyScreen,
    PropDoings propDoings, Phone phone, Action<Vector2, bool> aimAtSurface, TouchPicker people) {
    /// <summary>Nothing here is ever pressed on somebody.</summary>
    internal bool GrabPressed => false;

    // ---- the two hands' buttons: the left and the right mouse button, unless set to something else
    private readonly bool[] handDown = new bool[2], handClicked = new bool[2];
    private readonly int?[] handOfButton = new int?[2];   // (null while the button's up)

    internal bool HandDown(int side) => handDown[side];
    internal bool HandClicked(int side) => handClicked[side];

    internal void MapHandButtons(bool left, bool right) {
        var phoneHand = phone.TakenHand;
        for(var button = 0; button < 2; button++) {
            // (the phone out: either button is the free hand's. Settled as the button goes down - the phone put away or
            // changing hands with it held: still that hand's, till it's let go)
            if(button == 0 ? left : right) handOfButton[button] ??= phoneHand is { } busy ? 1 - busy : button;
            else handOfButton[button] = null;
        }
        for(var side = 0; side < 2; side++) {
            var wasDown = handDown[side];
            // (the hand the phone's in: not that one's to grab with)
            handDown[side] = side != phoneHand && (handOfButton[0] == side || handOfButton[1] == side);
            handClicked[side] = handDown[side] && !wasDown;
        }
        // (what a hand's button had lets go before this frame's clicks are tried)
        mouseOwner.HandButtons(handDown[0], handDown[1]);
    }

    internal readonly record struct GrabInput(bool Group, bool GrabOn, int? PhoneHand);

    internal void UpdateGrabOverlay(double now, GrabInput? keys, out bool grabOverlayUp) {
        grabOverlayUp = keys.HasValue;
        if(keys is not { } input) { EndGrab(); return; }

        // a see-through window over the whole screen, so clicks go to us and not to the game
        var viewport = ImGuiHelpers.MainViewport;
        ImGui.SetNextWindowPos(viewport.Pos);
        ImGui.SetNextWindowSize(viewport.Size);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        var open = ImGui.Begin("##GrabbySlappyOverlay", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoBackground |
            ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing |
            ImGuiWindowFlags.NoBringToFrontOnFocus | ImGuiWindowFlags.NoNav);
        ImGui.PopStyleVar();
        if(!open) { ImGui.End(); return; }
        // (the mouse on it, not on a window over it)
        grabOverlayUp = ImGui.IsWindowHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem);
        var mouse = tipsyScreen.Mouse(ImGui.GetMousePos());
        var draw = ImGui.GetWindowDrawList();
        // (an elbow of yours under the mouse, or in hand: the rest waits)
        var elbow = UpdateHoldElbow(mouse, now, draw, input, grabOverlayUp);
        ImGui.InvisibleButton("##GrabbySlappyArea", viewport.Size, ImGuiButtonFlags.MouseButtonLeft | ImGuiButtonFlags.MouseButtonRight);
        if(!elbow) {
            propDoings.RpFullSay();
            var over = ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem);
            // (somebody under the mouse, or in hand: them. Else what stands there)
            bool somebody;
            using(perf.Time("touch: under the mouse")) somebody = people.Update(mouse, now, over && !mouseOwner.Drags(MouseOwner.Kind.Lean), this, draw);
            if(over && !somebody && config.UseHands)
                using(perf.Time("lean: under the mouse")) aimAtSurface(mouse, input.GrabOn);
        }
        ImGui.End();
    }

    internal HandSlots OwnHands => holds.Own;

    internal void EndGrab() { mouseOwner.End(MouseOwner.Kind.HoldElbow); people.End(); }
}
