using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace PhoneSelfie;

/// <summary>What you do for the shot: a hand sign of the hand the phone leaves free, and one of the game's own expressions. Gone with the phone.</summary>
internal sealed class PhoneFaces(HeldFaces held) {
    private volatile SignChoice sign = new();

    /// <summary>The sign, made by the free hand.</summary>
    internal SignChoice Sign => sign;
    internal ushort Face => held.Mine;
    internal HeldFaces Held => held;

    /// <summary>The phone's put away.</summary>
    internal void Forget() {
        sign = new();
        held.Stop();
    }

    /// <summary>One hand can make it, away from the face.</summary>
    internal static bool Offered(Gesture kind) => PhoneGesture(kind) && !DevOnlySign(kind) && !AtFace(kind);

    internal void Pick(Gesture kind) => sign = sign with { Kind = kind };
    internal bool Animate { get => sign.Animate; set => sign = sign with { Animate = value }; }

    /// <summary>The next / last hand sign (after the last: none, then round again).</summary>
    internal void CycleSign(int step) {
        var kinds = new List<Gesture> { Gesture.None };
        for(var i = 1; i < GestureNames.Length; ++i) if(Offered((Gesture)i)) kinds.Add((Gesture)i);
        var at = kinds.IndexOf(sign.Kind);
        Pick(kinds[((at < 0 ? 0 : at) + step + kinds.Count) % kinds.Count]);
    }

    internal void Wear(ushort id) { if(id == 0) held.Stop(); else held.Wear(id); }

    /// <summary>The next / last of the game's expressions, in the list's order (after the last: none, then round again).</summary>
    internal void CycleFace(int step) {
        var all = held.All();
        var at = (held.Mine == 0 ? 0 : held.IndexOf(held.Mine) + 1) + step;
        at = (at + all.Count + 1) % (all.Count + 1);
        Wear(at == 0 ? (ushort)0 : all[at - 1].Id);
    }
}

/// <summary>On the phone's bar: your sign and your face, each a list between two arrows.</summary>
internal sealed class PhonePoseBar(PhoneFaces faces) {
    private readonly PickList signs = new(), looks = new();

    internal void Draw(float height) {
        var choice = faces.Sign;
        var active = choice.Kind != Gesture.None;
        var gap = ImGui.GetStyle().ItemSpacing.X;
        var boxes = MathF.Floor((ImGui.GetContentRegionAvail().X - 4 * height - gap) / 2);   // (the two lists', each with its arrows: half the room there is)
        if(PickList.Arrow(true, "signBack", height)) faces.CycleSign(-1);
        if(ImGui.IsItemHovered()) PluginTip.Text("Previous hand sign");
        ImGui.SameLine(0, 0);
        PickList.PushStyle();
        if(PickList.Begin("##phoneSign", active ? SignIcon(choice.Kind) : FontAwesomeIcon.HandPeace, active ? GestureNames[(int)choice.Kind] : "Hand signs", boxes, active)) {
            var animate = faces.Animate;
            if(ImGui.Checkbox("Animate", ref animate)) faces.Animate = animate;
            if(signs.Signs(choice.Kind, PhoneFaces.Offered) is { } picked) faces.Pick(picked);
            ImGui.EndCombo();
        } else if(ImGui.IsItemHovered()) PluginTip.Text("Hand signs");
        PickList.PopStyle();
        ImGui.SameLine(0, 0);
        if(PickList.Arrow(false, "signNext", height)) faces.CycleSign(1);
        if(ImGui.IsItemHovered()) PluginTip.Text("Next hand sign");
        ImGui.SameLine();
        if(PickList.Arrow(true, "faceBack", height)) faces.CycleFace(-1);
        if(ImGui.IsItemHovered()) PluginTip.Text("Previous expression");
        ImGui.SameLine(0, 0);
        var all = faces.Held.All();
        var worn = faces.Face == 0 ? -1 : faces.Held.IndexOf(faces.Face);
        PickList.PushStyle();
        if(PickList.Begin("##phoneFaces", FontAwesomeIcon.Smile, worn >= 0 ? all[worn].Name : "Expressions", boxes, worn >= 0)) {
            if(looks.Faces(all, faces.Face) is { } picked) faces.Wear(picked);
            ImGui.EndCombo();
        } else if(ImGui.IsItemHovered()) PluginTip.Text("Expressions");
        PickList.PopStyle();
        ImGui.SameLine(0, 0);
        if(PickList.Arrow(false, "faceNext", height)) faces.CycleFace(1);
        if(ImGui.IsItemHovered()) PluginTip.Text("Next expression");
    }
}
