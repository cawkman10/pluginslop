using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Gui.Dtr;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Interface;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Interface.Utility;

namespace GrabbySlappy;

/// <summary>How a note over the game is written.</summary>
internal static class NoteStyle {
    internal static float NoteEdge => 2 * UiScale;
    internal static float NotePadX => 10 * UiScale;
    internal static float NotePadY => 4 * UiScale;
    internal static float TitlePx => 16 * UiScale;
    internal static float HintPx => 14 * UiScale;
    internal static float IconPx => 17 * UiScale;

    internal static Vector2 Measure(ImFontPtr font, float px, string text) {
        ImGui.PushFont(font);
        try { return ImGui.CalcTextSize(text) * (px / ImGui.GetFontSize()); }
        finally { ImGui.PopFont(); }
    }
}
