using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using static PhoneSelfie.NoteStyle;

namespace PhoneSelfie;

/// <summary>The lists of hand signs and faces on the phone - yours, and those of the people around: a search, an icon by each, your
/// saved faces first.</summary>
internal sealed class PickList {
    private static readonly (string Name, Gesture First, Gesture Last)[] SignGroups = {
        ("One hand", Gesture.Wave, Gesture.MiddleFinger),
        ("Everyday", Gesture.Salute, Gesture.ThumbsDown), ("Expressive", Gesture.FingerHeart, Gesture.PinkyPromise), ("Poses", Gesture.CrossedArms, Gesture.CheekHook),
    };

    private string search = string.Empty;
    private bool enter;             // (Enter in the search: the first one found)
    private bool headingDue;        // (a group's name: only once there's one of it to show)
    private string heading = string.Empty;

    internal static void PushStyle() {
        ImGui.PushStyleColor(ImGuiCol.PopupBg, new Vector4(.07f, .07f, .11f, .98f));
        ImGui.PushStyleColor(ImGuiCol.Header, new Vector4(.43f, .29f, .68f, 1));
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, new Vector4(.28f, .25f, .39f, 1));
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, new Vector4(.36f, .24f, .56f, 1));
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Vector4.Zero);
    }
    internal static void PopStyle() => ImGui.PopStyleColor(5);

    /// <summary>The next / last arrow at a list's end: one piece with its box.</summary>
    internal static bool Arrow(bool left, string id, float size) {
        var pressed = ImGui.InvisibleButton("##arrow" + id, new Vector2(size));
        var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(min, max, ImGui.GetColorU32(ImGui.IsItemActive() ? ImGuiCol.ButtonActive : ImGui.IsItemHovered() ? ImGuiCol.ButtonHovered : ImGuiCol.Button),
            ImGui.GetStyle().FrameRounding, left ? ImDrawFlags.RoundCornersLeft : ImDrawFlags.RoundCornersRight);
        using var iconFont = SharpFonts.Icon();
        var glyph = (left ? FontAwesomeIcon.ChevronLeft : FontAwesomeIcon.ChevronRight).ToIconString();
        draw.AddText((min + max - ImGui.CalcTextSize(glyph)) / 2, ImGui.GetColorU32(ImGuiCol.Text), glyph);
        return pressed;
    }

    /// <summary>A list's own box, shut - between its two arrows: the icon and name of what's picked. (True: it's open - EndCombo when done.)</summary>
    internal static bool Begin(string id, FontAwesomeIcon icon, string name, float wide, bool lit) {
        var glyph = icon.ToIconString();
        var px = ImGui.GetFontSize();
        var room = 1.35f * px;
        var font = SharpFonts.For(px, true);
        var size = Measure(font, px, glyph);
        var pad = ImGui.GetStyle().FramePadding;
        var at = ImGui.GetCursorScreenPos();
        var tall = ImGui.GetFrameHeight();
        var draw = ImGui.GetWindowDrawList();   // (the box's own window: open, the list is the one being drawn)
        ImGui.SetNextItemWidth(wide);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(2 * pad.X + room, pad.Y));
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 0f);
        var open = ImGui.BeginCombo(id, name, ImGuiComboFlags.HeightLargest | ImGuiComboFlags.NoArrowButton);
        ImGui.PopStyleVar(2);
        draw.AddText(font, px, at + new Vector2(pad.X + (room - size.X) / 2, (tall - size.Y) / 2), ImGui.GetColorU32(lit ? new Vector4(.78f, .62f, 1, 1) : new Vector4(.96f, .95f, 1, 1)), glyph);
        // (a list, not just a name: a small mark at its end)
        var mark = at + new Vector2(wide - pad.X - .4f * px, tall / 2);
        draw.AddTriangleFilled(mark + new Vector2(-.24f, -.12f) * px, mark + new Vector2(.24f, -.12f) * px, mark + new Vector2(0, .16f) * px, 0x88FFFFFF);
        return open;
    }

    /// <summary>The search over a list.</summary>
    private void Search(float wide) {
        if(ImGui.IsWindowAppearing()) { search = string.Empty; ImGui.SetKeyboardFocusHere(); }
        ImGui.SetNextItemWidth(wide);
        enter = ImGui.InputTextWithHint("##picksearch", "Search...", ref search, 64, ImGuiInputTextFlags.EnterReturnsTrue) && search.Trim().Length > 0;
        headingDue = false;
    }

    private void Heading(string name) { heading = name; headingDue = true; }

    /// <summary>A line of a list, if the search has it. True: picked.</summary>
    private bool Row(string id, FontAwesomeIcon icon, string name, bool on, bool dev = false) {
        var query = search.Trim();
        if(query.Length > 0 && !name.Contains(query, StringComparison.OrdinalIgnoreCase)) return false;
        if(headingDue) {
            headingDue = false;
            ImGui.Spacing();
            ImGui.TextDisabled(heading);
        }
        var em = ImGui.GetFontSize();
        var tall = MathF.Ceiling(1.55f * em);
        var at = ImGui.GetCursorScreenPos();
        var pressed = ImGui.Selectable("##pick" + id, on, ImGuiSelectableFlags.None, new Vector2(0, tall));
        if(on && ImGui.IsWindowAppearing()) ImGui.SetScrollHereY();
        var colour = ImGui.GetColorU32(dev ? new Vector4(1, .42f, .42f, 1) : new Vector4(.96f, .95f, 1, 1));
        var draw = ImGui.GetWindowDrawList();
        using(SharpFonts.Icon()) {
            var glyph = icon.ToIconString();
            var size = ImGui.CalcTextSize(glyph);
            draw.AddText(at + new Vector2(em - size.X / 2, (tall - size.Y) / 2), colour, glyph);
        }
        draw.AddText(at + new Vector2(2.15f * em, (tall - em) / 2), colour, name);
        if(!enter) return pressed;
        enter = false;
        return true;
    }

    private static bool BeginRows(float wide, float lines) => ImGui.BeginChild("##pickrows", new Vector2(wide, MathF.Min(lines * ImGui.GetFontSize(), .45f * ImGui.GetMainViewport().Size.Y)));

    internal static float Wide => MathF.Max(17 * ImGui.GetFontSize(), ImGui.GetContentRegionAvail().X);

    /// <summary>The signs (in an open popup), searched. Not null: the one picked - and the list shut.</summary>
    internal Gesture? Signs(Gesture now, Func<Gesture, bool> offered) {
        var wide = Wide;
        Search(wide);
        Gesture? picked = null;
        if(BeginRows(wide, 24)) {
            if(Row("none", FontAwesomeIcon.Ban, "No sign", now == Gesture.None)) picked = Gesture.None;
            foreach(var (name, first, last) in SignGroups) {
                Heading(name);
                for(var kind = first; kind <= last; kind++)
                    if(GestureNames[(int)kind].Length != 0 && offered(kind) && Row(((int)kind).ToString(), SignIcon(kind), GestureNames[(int)kind], kind == now, DevOnlySign(kind))) picked = kind;
            }
            headingDue = false;
        }
        ImGui.EndChild();
        if(picked != null) ImGui.CloseCurrentPopup();
        return picked;
    }

    /// <summary>The game's own expressions (in an open popup), searched. Not null: the one picked, 0 for none.</summary>
    internal ushort? Faces(List<(ushort Id, string Name)> faces, ushort now) {
        var wide = Wide;
        Search(wide);
        ushort? picked = null;
        if(BeginRows(wide, 24)) {
            if(Row("none", FontAwesomeIcon.Ban, "No expression", now == 0)) picked = 0;
            foreach(var (id, name) in faces) if(Row("f" + id, FontAwesomeIcon.Smile, name, id == now)) picked = id;
        }
        ImGui.EndChild();
        if(picked != null) ImGui.CloseCurrentPopup();
        return picked;
    }
}
