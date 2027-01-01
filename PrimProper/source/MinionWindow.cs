using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

/// <summary>Your minion: in your arms or on your head, moved a little, thrown, put down.</summary>
internal sealed class MinionWindow(Settings config, Minions minions, Action save) : ZoomWindow("Minion###PrimProperMinion", ImGuiWindowFlags.AlwaysAutoResize, whole: true) {
    protected override void DrawBody() {
        var wide = MathF.Max(280 * UiScale, ImGui.GetFontSize() * 19f);
        var half = (wide - ImGui.GetStyle().ItemSpacing.X) / 2;
        if(Look.Tabs("minionway", wide, Minions.Ways, config.MinionWay) is >= 0 and var way && way != config.MinionWay) { if(minions.Holding) minions.Take(way); else { config.MinionWay = way; save(); } }
        if(!minions.Holding) {
            if(Look.ToolButton("Pick up", FontAwesomeIcon.ArrowUp, wide, Look.Coral)) minions.Toggle();
        } else {
            if(Look.ToolButton(minions.Aiming ? "Never mind" : "Throw", FontAwesomeIcon.Bullseye, half, Look.Coral, active: minions.Aiming)) minions.Aim();
            ImGui.SameLine();
            if(Look.ToolButton("Put down", FontAwesomeIcon.ArrowDown, half, Look.Coral)) minions.PutDown();
        }
        // (theirs to set: hair, hats and minions are all sizes)
        float up = config.MinionUp * 100, out_ = config.MinionOut * 100, turn = config.MinionTurn * 180 / MathF.PI, most = Minions.Most * 100;
        var set = false;
        if(PanelSlider("Height", ref up, -most, most, 0, "%.0f cm", null, wide, ref set)) config.MinionUp = up / 100;
        if(PanelSlider("Forward", ref out_, -most, most, 0, "%.0f cm", null, wide, ref set)) config.MinionOut = out_ / 100;
        if(PanelSlider("Turn", ref turn, -180, 180, 0, "%.0f°", null, wide, ref set)) config.MinionTurn = turn * MathF.PI / 180;
        if(config.MinionWay == Minions.Arms) {
            Hand("Left hand", ref config.MinionLeftUp, ref config.MinionLeftSide, wide, ref set);
            Hand("Right hand", ref config.MinionRightUp, ref config.MinionRightSide, wide, ref set);
        }
        if(set) save();
        ImGui.TextDisabled("Pairs on Slappy only see your arms move.");
    }

    private static void Hand(string which, ref float up, ref float side, float wide, ref bool set) {
        ImGui.Spacing();
        ImGui.TextDisabled(which);
        ImGui.PushID(which);
        float high = up * 100, out_ = side * 100, most = Minions.HandMost * 100;
        if(PanelSlider("Height", ref high, -most, most, 0, "%.0f cm", null, wide, ref set)) up = high / 100;
        if(PanelSlider("Outward", ref out_, -most, most, 0, "%.0f cm", "Away from the minion, or further in under it.", wide, ref set)) side = out_ / 100;
        ImGui.PopID();
    }
}
