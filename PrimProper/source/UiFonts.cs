using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

/// <summary>Dalamud's fonts - or, drawing the windows without the game (tools/shots), some of its own.</summary>
internal static class UiFonts {
    internal static (ImFontPtr Default, ImFontPtr Icons, float SizePx)? Instead;

    internal static ImFontPtr Default => Instead?.Default ?? UiBuilder.DefaultFont;
    internal static ImFontPtr Icons => Instead?.Icons ?? UiBuilder.IconFont;
    // (a text box of Dalamud's needs the game round it: without, only how one looks)
    internal static bool TextBox(string label, string hint, ref string text, int most, ImGuiInputTextFlags flags = ImGuiInputTextFlags.None) =>
        Instead == null ? ImGui.InputTextWithHint(label, hint, ref text, most, flags) : Drawn(label, text.Length > 0 ? text : hint, text.Length > 0);
    internal static bool TextBox(string label, ref string text, int most, ImGuiInputTextFlags flags = ImGuiInputTextFlags.None) =>
        Instead == null ? ImGui.InputText(label, ref text, most, flags) : Drawn(label, text, true);
    private static bool Drawn(string label, string text, bool written) {
        ImGui.PushStyleColor(ImGuiCol.Button, ImGui.GetColorU32(ImGuiCol.FrameBg));
        ImGui.PushStyleColor(ImGuiCol.Text, ImGui.GetColorU32(written ? ImGuiCol.Text : ImGuiCol.TextDisabled));
        ImGui.PushStyleVar(ImGuiStyleVar.ButtonTextAlign, new System.Numerics.Vector2(0, .5f));
        ImGui.Button(text + label, new System.Numerics.Vector2(ImGui.CalcItemWidth(), 0));
        ImGui.PopStyleVar();
        ImGui.PopStyleColor(2);
        return false;
    }

    internal static float SizePx => Instead?.SizePx ?? UiBuilder.DefaultFontSizePx;
}
