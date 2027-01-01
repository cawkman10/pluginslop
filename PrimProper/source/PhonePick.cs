using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using static GrabbySlappy.NoteStyle;

namespace GrabbySlappy;

/// <summary>The lists of hand signs and faces on the phone - yours, and those of the people around: a search, an icon by each, your
/// saved faces first.</summary>
internal sealed class PickList {
    private static readonly (string Name, Gesture First, Gesture Last)[] SignGroups = {
        ("One hand", Gesture.Wave, Gesture.MiddleFinger), ("Two hands", Gesture.Heart, Gesture.Prayer),
        ("Everyday", Gesture.Salute, Gesture.ThumbsDown), ("Expressive", Gesture.FingerHeart, Gesture.PinkyPromise), ("Poses", Gesture.CrossedArms, Gesture.CheekHook),
    };

    private string search = string.Empty;
    private bool enter;             // (Enter in the search: the first one found)
    private bool headingDue;        // (a group's name: only once there's one of it to show)
    private string heading = string.Empty;

    internal static void PushStyle() {
        ImGui.PushStyleColor(ImGuiCol.PopupBg, Look.Sunk);
        ImGui.PushStyleColor(ImGuiCol.Header, Look.RaisedHeld);
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, Look.RaisedOver);
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, Look.RaisedHeld);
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
        draw.AddText(font, px, at + new Vector2(pad.X + (room - size.X) / 2, (tall - size.Y) / 2), ImGui.GetColorU32(lit ? Look.Accent : Look.Soft), glyph);
        // (a list, not just a name: a small mark at its end)
        var mark = at + new Vector2(wide - pad.X - .4f * px, tall / 2);
        draw.AddTriangleFilled(mark + new Vector2(-.24f, -.12f) * px, mark + new Vector2(.24f, -.12f) * px, mark + new Vector2(0, .16f) * px, 0x88FFFFFF);
        return open;
    }

    /// <summary>Over the signs: how the one that's up is done. True: put its hand back where it was.</summary>
    internal static bool SignOptions(ref SignChoice sign, bool moved) {
        var wide = Wide;
        var gap = ImGui.GetStyle().ItemSpacing.X;
        var tall = MathF.Ceiling(1.6f * ImGui.GetFontSize());
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(gap, (tall - ImGui.GetFontSize()) / 2));
        var half = new Vector2((wide - gap) / 2, tall);
        if(PhoneButton("Animate", half, sign.Animate)) sign = sign with { Animate = !sign.Animate };
        ImGui.SameLine();
        if(PhoneButton("Matching face", half, sign.Face)) sign = sign with { Face = !sign.Face };
        if(ImGui.IsItemHovered()) PluginTip.Text("Use each sign's matching expression.");
        if(LeftOutSign(sign.Kind) && sign.Face && PhoneButton("Tongue", new Vector2(wide, tall), sign.Tongue)) sign = sign with { Tongue = !sign.Tongue };
        ImGui.BeginDisabled(!moved);
        var back = PhoneButton("Reset hand position", new Vector2(wide, tall));
        ImGui.EndDisabled();
        ImGui.PopStyleVar();
        return back;
    }

    /// <summary>The search over a list.</summary>
    private void Search(float wide) {
        if(ImGui.IsWindowAppearing()) { search = string.Empty; ImGui.SetKeyboardFocusHere(); }
        ImGui.SetNextItemWidth(wide);
        enter = UiFonts.TextBox("##picksearch", "Search...", ref search, 64, ImGuiInputTextFlags.EnterReturnsTrue) && search.Trim().Length > 0;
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
        var colour = ImGui.GetColorU32(dev ? new Vector4(1, .42f, .42f, 1) : Look.Soft);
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

    /// <summary>The faces (in an open popup), searched, the saved ones first. Not null: the one picked -
    /// the list stays open, to see it and to set it (FaceTuning).</summary>
    internal FacePick? Faces(List<FacePick> picks, FacePick now, string none) {
        var wide = Wide;
        Search(wide);
        FacePick? picked = null;
        if(BeginRows(wide, 18)) {
            var group = -1;
            var line = 0;
            foreach(var pick in picks) {
                var its = pick.Saved != null ? 3 : pick.Id == 0 ? -1 : FaceGroup(pick.Id);
                if(its != group) Heading((group = its) switch { 3 => "Favorites", 2 => "Expressions", 1 => "Everyday", _ => "More expressions" });
                var look = IdleLookFor(pick.Id);
                if(Row("f" + line++, pick.Saved is { } fav ? FavoriteIcon(fav) : look?.Icon ?? FontAwesomeIcon.Meh, pick.Saved?.Name ?? look?.Style.Name ?? none, pick == now)) picked = pick;
            }
            headingDue = false;
        }
        ImGui.EndChild();
        return picked;
    }

    /// <summary>Under the faces: how strong each part of it is, and the tongue. True: something's been changed -
    /// Done: and let go of.</summary>
    internal static bool FaceTuning(IdleFacePreset p, bool any, bool plain, out bool done) {
        var changed = false;
        var let = false;
        var wide = Wide;
        var gap = ImGui.GetStyle().ItemSpacing.X;
        var em = ImGui.GetFontSize();
        var tall = MathF.Ceiling(1.6f * em);
        var line = ImGui.GetCursorScreenPos();
        ImGui.GetWindowDrawList().AddLine(line, line + new Vector2(wide, 0), ImGui.GetColorU32(Look.Line));
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + gap);
        ImGui.PushStyleColor(ImGuiCol.SliderGrab, Look.Accent);
        ImGui.PushStyleColor(ImGuiCol.SliderGrabActive, Look.AccentOver);
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, Look.RaisedOver);
        ImGui.PushStyleColor(ImGuiCol.FrameBgActive, Look.RaisedHeld);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(gap, (tall - em) / 2));
        ImGui.BeginDisabled(!any);
        bool Slider(string name, ref float value, float least, float most, float usual, string format, float times, float indent) {
            if(indent > 0) ImGui.SetCursorPosX(ImGui.GetCursorPosX() + indent);
            ImGui.SetNextItemWidth(wide - indent);
            var shown = value * times;
            var moved = ImGui.SliderFloat("##tune" + name, ref shown, least * times, most * times, name + "  " + format, ImGuiSliderFlags.AlwaysClamp);
            if(moved) value = Math.Clamp(shown / times, least, most);
            let |= ImGui.IsItemDeactivatedAfterEdit();
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { value = usual; moved = let = true; }
            changed |= moved;
            return moved;
        }
        // (chained: one for the whole face)
        if(PhoneIcon(p.Linked ? FontAwesomeIcon.Link : FontAwesomeIcon.Unlink, "chain", tall, p.Linked)) {
            p.Linked = !p.Linked;
            if(p.Linked) p.MouthStrength = p.CheekStrength = p.Strength;
            changed = let = true;
        }
        if(ImGui.IsItemHovered()) PluginTip.Text(p.Linked ? "Adjust upper face, mouth, and cheeks separately." : "Use one strength slider for the whole face.");
        ImGui.SameLine();
        var aside = tall + gap;
        void Percent(string name, ref float value, float least, float usual, float indent) => Slider(name, ref value, least, MaxIdleStrength, usual, "%.0f%%", 100, indent);
        wide -= aside;
        if(p.Linked) {
            Percent("Face", ref p.Strength, MinIdleStrength, SettingsDefaults.IdleFaceStrength, 0);
            p.MouthStrength = p.CheekStrength = p.Strength;
        } else {
            Percent("Upper face", ref p.Strength, MinIdleStrength, SettingsDefaults.IdleFaceStrength, 0);
            wide += aside;
            Percent("Mouth", ref p.MouthStrength, 0, SettingsDefaults.IdleMouthStrength, aside);
            Percent("Cheeks", ref p.CheekStrength, 0, SettingsDefaults.IdleCheekStrength, aside);
            wide -= aside;
        }
        wide += aside;
        // (one or the other: it drips off the lip, with the tongue in)
        var half = new Vector2(plain ? wide : (wide - gap) / 2, tall);
        if(!plain) { if(PhoneButton("Tongue", half, p.Tongue)) { p.Tongue = !p.Tongue; p.Drool &= !p.Tongue; changed = let = true; } ImGui.SameLine(0, gap); }
        if(PhoneButton("Drool", half, p.Drool && !p.Tongue)) { p.Drool = !p.Drool || p.Tongue; p.Tongue = false; changed = let = true; }
        if(!plain) {
            if(p.Tongue) {
                Slider("Tongue tilt", ref p.TongueLift, -TongueLiftMost, TongueLiftMost, 0, "%+.0f\u00b0", 1, 0);
                Slider("Tongue side", ref p.TongueSide, -TongueLiftMost, TongueLiftMost, 0, "%+.0f\u00b0", 1, 0);
            }
        }
        ImGui.EndDisabled();
        ImGui.PopStyleVar();
        ImGui.PopStyleColor(4);
        done = let;
        return changed;
    }
}
