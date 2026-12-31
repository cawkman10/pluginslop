using System;
using Dalamud.Game.ClientState.Conditions;

namespace GrabbySlappy;

/// <summary>The grab keys and the mouse: a hand on what's around you, a prop put down, an elbow swung.</summary>
/// <param name="handsRunning">Hands can be posed: we're on the bone update, and their part of it isn't left out for now.</param>
internal sealed class Interaction(Settings config, Keys keys, Grabbing grabbing, Phone phone, Func<bool> handsRunning) {
    /// <summary>The grab keys held: our see-through window over the screen is up, the mouse on it - "over a window", but not one over it.</summary>
    internal bool OverlayUp => overlayUp;
    private bool overlayUp;

    private int CapturingKey => keys.Capturing;

    internal void HandButtons() => grabbing.MapHandButtons(CapturingKey == 0 && keys.Down(config.LeftHandKey), CapturingKey == 0 && keys.Down(config.RightHandKey));

    /// <summary>Whether a hand may be put on anything at all now, whatever's pressed.</summary>
    private bool GrabAllowed() => config.Enabled && handsRunning() && Moment.LoggedIn &&
        !Conditions[ConditionFlag.InCombat] && !InPvPMatch &&   // never in combat / PvP
        (config.InGpose || !Moment.GPosing) && (config.InDuty || !InDuty || InCutscene);

    internal void Update() {
        using var scope = new Acting(grabbing.OwnHands).Begin();
        HandButtons();
        var group = CapturingKey == 0 && keys.Down(config.GroupKey);
        var grabOn = CapturingKey == 0 && keys.Down(config.Key);
        Grabbing.GrabInput? held = GrabAllowed() && (grabOn || group) ? new(group, grabOn, phone.TakenHand) : null;
        grabbing.UpdateGrabOverlay(clock.Elapsed.TotalSeconds, held, out overlayUp);
    }
}
