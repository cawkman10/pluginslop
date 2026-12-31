using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

/// <summary>What everything's drawn with. A card table: green felt, ivory for what's on, red only for what ends something.</summary>
internal static partial class Look {
    internal static readonly Vector4 White = new(1f, 1f, 1f, 1f);

    // ---- the felt, and what stands on it
    internal static readonly Vector4 Ground = new(0.106f, 0.149f, 0.133f, 0.98f);
    internal static readonly Vector4 Sunk = new(0.078f, 0.114f, 0.102f, 1f);
    internal static readonly Vector4 Raised = new(0.153f, 0.212f, 0.188f, 1f);
    internal static readonly Vector4 RaisedOver = new(0.204f, 0.286f, 0.251f, 1f);
    internal static readonly Vector4 RaisedHeld = new(0.243f, 0.337f, 0.298f, 1f);
    internal static readonly Vector4 Line = new(0.235f, 0.314f, 0.278f, 1f);
    // ---- the ink
    internal static readonly Vector4 Soft = new(0.937f, 0.910f, 0.847f, 1f);
    internal static readonly Vector4 Muted = new(0.627f, 0.698f, 0.639f, 1f);
    // ---- on: ivory, with the felt's green for its ink
    internal static readonly Vector4 Accent = new(0.918f, 0.859f, 0.702f, 1f);
    internal static readonly Vector4 AccentOver = new(0.965f, 0.918f, 0.792f, 1f);
    internal static readonly Vector4 OnAccent = new(0.106f, 0.149f, 0.133f, 1f);
    // ---- what a colour says something with
    internal static readonly Vector4 Stop = new(0.710f, 0.263f, 0.184f, 1f);
    internal static readonly Vector4 StopHover = new(0.800f, 0.341f, 0.251f, 1f);
    internal static readonly Vector4 Bad = new(0.925f, 0.506f, 0.420f, 1f);
    internal static readonly Vector4 Good = new(0.561f, 0.796f, 0.545f, 1f);
    internal static readonly Vector4 Wait = new(0.886f, 0.663f, 0.294f, 1f);

    // (the names the windows ask for a colour by: there's one for what's on, whoever asks)
    internal static readonly Vector4 Coral = Bad, CoralLit = Stop;
    internal static readonly Vector4 Teal = Accent, Violet = Accent, Amber = Accent, Sky = Accent;
    internal static readonly Vector4 TealLit = Accent, VioletLit = Accent, AmberLit = Accent;
    internal static readonly Vector4 PanelAccent = Accent;
    internal static readonly Vector4 PanelSelection = Accent;
    internal static readonly Vector4 ActionBackground = Raised;
    internal static Vector4 ActionHover(bool pressed) => pressed ? RaisedHeld : RaisedOver;
    internal static Vector4 ChromeHover => RaisedOver;
    internal static Vector4 ChromeActive => RaisedHeld;

    internal static float Scale => UiScale;
    internal static float Em => ImGui.GetFontSize();
    internal static float Corner => 3 * Scale;
    internal static float TileHeight => 32 * Scale;
    internal static float BlockGap => 10 * Scale;   // (between one section and the next)

    // ---------------------------------------------------------------- ImGui's own things

    /// <summary>ImGui's own colours and measures, as the rest: around all our windows (Frame.cs), so the title bars, menus and tooltips too.</summary>
    internal readonly struct Skin {
        private const int Colours = 38, Measures = 10;
        internal static Skin Push() {
            void C(ImGuiCol which, Vector4 colour) => ImGui.PushStyleColor(which, colour);
            var clear = Vector4.Zero;
            C(ImGuiCol.Text, Soft); C(ImGuiCol.TextDisabled, Muted); C(ImGuiCol.WindowBg, Ground); C(ImGuiCol.ChildBg, clear); C(ImGuiCol.PopupBg, Sunk);
            C(ImGuiCol.Border, Line); C(ImGuiCol.BorderShadow, clear); C(ImGuiCol.FrameBg, Sunk); C(ImGuiCol.FrameBgHovered, Raised); C(ImGuiCol.FrameBgActive, RaisedOver);
            C(ImGuiCol.TitleBg, Sunk); C(ImGuiCol.TitleBgActive, Sunk); C(ImGuiCol.TitleBgCollapsed, Sunk); C(ImGuiCol.MenuBarBg, Sunk);
            C(ImGuiCol.ScrollbarBg, clear); C(ImGuiCol.ScrollbarGrab, RaisedOver); C(ImGuiCol.ScrollbarGrabHovered, RaisedHeld); C(ImGuiCol.ScrollbarGrabActive, Muted);
            C(ImGuiCol.CheckMark, Accent); C(ImGuiCol.SliderGrab, Accent); C(ImGuiCol.SliderGrabActive, AccentOver);
            C(ImGuiCol.Button, Raised); C(ImGuiCol.ButtonHovered, RaisedOver); C(ImGuiCol.ButtonActive, RaisedHeld);
            C(ImGuiCol.Header, RaisedOver); C(ImGuiCol.HeaderHovered, RaisedOver); C(ImGuiCol.HeaderActive, RaisedHeld);
            C(ImGuiCol.Separator, Line); C(ImGuiCol.SeparatorHovered, Muted); C(ImGuiCol.SeparatorActive, Accent);
            C(ImGuiCol.ResizeGrip, clear); C(ImGuiCol.ResizeGripHovered, Line); C(ImGuiCol.ResizeGripActive, Accent);
            C(ImGuiCol.Tab, Sunk); C(ImGuiCol.TabHovered, RaisedOver); C(ImGuiCol.TabActive, Raised);
            C(ImGuiCol.TextSelectedBg, RaisedHeld); C(ImGuiCol.PlotHistogram, Accent);
            var s = Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;
            ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 4 * s); ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 3 * s); ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, 3 * s);
            ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarRounding, 3 * s); ImGui.PushStyleVar(ImGuiStyleVar.GrabRounding, 2 * s); ImGui.PushStyleVar(ImGuiStyleVar.TabRounding, 3 * s);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 1f); ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 0f); ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(10, 10) * s);
            ImGui.PushStyleVar(ImGuiStyleVar.GrabMinSize, 5 * s);   // (a thin one: the value's written behind it)
            return default;
        }
        internal void Pop() { ImGui.PopStyleVar(Measures); ImGui.PopStyleColor(Colours); }
    }

    /// <summary>(A window's own buttons: ImGui's are as they should be already.)</summary>
    internal readonly ref struct PanelStyle {
        public PanelStyle() { }
        public void Dispose() { }
    }

    // ---------------------------------------------------------------- the pieces

    /// <summary>A section's name, over it.</summary>
    internal static void Label(string text) {
        var at = ImGui.GetCursorScreenPos();
        ImGui.GetWindowDrawList().AddText(at, ImGui.GetColorU32(Muted), text);
        ImGui.SetCursorScreenPos(at + new Vector2(0, ImGui.GetTextLineHeight() + 4 * Scale));
    }

    /// <summary>A thing behind something else (the Quick Bar): the same ground, a line around it.</summary>
    internal static void CardBack(ImDrawListPtr draw, Vector2 min, Vector2 max, Vector4 accent) {
        draw.AddRectFilled(min, max, ImGui.GetColorU32(Ground), 4 * Scale);
        draw.AddRect(min, max, ImGui.GetColorU32(Line), 4 * Scale);
    }

    /// <summary>The round ground of what floats over the game.</summary>
    internal static void Disc(ImDrawListPtr draw, Vector2 at, float across, float alpha, bool lit = false) {
        draw.AddCircleFilled(at, across / 2, ImGui.GetColorU32(Ground with { W = .94f * alpha }), 48);
        draw.AddCircle(at, across / 2, ImGui.GetColorU32((lit ? Accent : Line) with { W = alpha }), 48, 1.2f * Scale);
    }

    /// <summary>A button with its icon and name at the left and, at the right, what's on now.</summary>
    internal static bool RowButton(string id, FontAwesomeIcon icon, string text, string? says, Vector2 size, bool lit) {
        var at = ImGui.GetCursorScreenPos();
        var pressed = ImGui.InvisibleButton(id, size);
        var over = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(at, at + size, ImGui.GetColorU32(Fill(lit, over, ImGui.IsItemActive())), Corner);
        IconText(draw, at + new Vector2(17 * Scale, size.Y / 2), icon, lit ? OnAccent : Muted, 0.95f);
        var x = 34 * Scale;
        var y = (size.Y - ImGui.GetTextLineHeight()) / 2;
        draw.AddText(at + new Vector2(x, y), ImGui.GetColorU32(lit ? OnAccent : Soft), text);
        if(string.IsNullOrEmpty(says)) return pressed;
        // (cut off at the name, if it's longer than there's room for)
        var from = x + ImGui.CalcTextSize(text).X + 10 * Scale;
        var wide = ImGui.CalcTextSize(says).X;
        var room = size.X - from - 10 * Scale;
        if(room < 16 * Scale) return pressed;
        if(wide > room) {
            while(says.Length > 1 && ImGui.CalcTextSize(says + "...").X > room) says = says[..^1];
            says = says.TrimEnd() + "...";
            wide = ImGui.CalcTextSize(says).X;
        }
        draw.AddText(at + new Vector2(size.X - 10 * Scale - wide, y), ImGui.GetColorU32((lit ? OnAccent : Muted) with { W = lit ? 0.72f : 1f }), says);
        return pressed;
    }

    /// <summary>An icon by itself: nothing behind it till the mouse is on it.</summary>
    internal static bool GlyphButton(string id, FontAwesomeIcon icon, float size, bool lit = false) {
        var at = ImGui.GetCursorScreenPos();
        var pressed = ImGui.InvisibleButton("##glyph" + id, new Vector2(size));
        var over = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();
        if(over) draw.AddRectFilled(at, at + new Vector2(size), ImGui.GetColorU32(ImGui.IsItemActive() ? RaisedHeld : RaisedOver), Corner);
        IconText(draw, at + new Vector2(size / 2), icon, lit ? Accent : over ? Soft : Muted, 0.95f);
        return pressed;
    }

    private static Vector4 Fill(bool lit, bool over, bool held) => lit ? (over ? AccentOver : Accent) : held ? RaisedHeld : over ? RaisedOver : Raised;

    internal static bool ActionTile(string id, FontAwesomeIcon? icon, string? text, Vector2 size,
        bool lit, Vector4 accent, Vector4 fill, bool missing = false, bool coloured = false) => ActionButton("##action" + id, icon, text, size, lit, accent, fill, missing, coloured);

    /// <summary>A button: an icon and a word from the left, one of them alone in the middle. On: ivory.</summary>
    internal static bool ActionButton(string id, FontAwesomeIcon? icon, string? text, Vector2 size,
        bool lit, Vector4 accent, Vector4 fill, bool missing = false, bool coloured = true) {
        var at = ImGui.GetCursorScreenPos();
        var pressed = ImGui.InvisibleButton(id, size);
        var over = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(at, at + size, ImGui.GetColorU32(Fill(lit, over, ImGui.IsItemActive())), Corner);
        var ink = lit ? OnAccent : missing && !over ? Muted : Soft;
        var label = text == null ? Vector2.Zero : ImGui.CalcTextSize(text);
        // (room for it: the icons under one another, the names too - in the middle they'd start all over the place)
        if(icon is { } first && text != null && size.X >= label.X + 38 * Scale) {
            IconText(draw, at + new Vector2(16 * Scale, size.Y / 2), first, lit ? OnAccent : over ? Soft : Muted, 0.92f);
            draw.AddText(at + new Vector2(30 * Scale, (size.Y - label.Y) / 2), ImGui.GetColorU32(ink), text);
            return pressed;
        }
        var centre = at + size / 2;
        if(icon is { } glyph) {
            IconText(draw, centre - new Vector2(text == null ? 0 : (label.X + 6 * Scale) / 2, 0), glyph, lit ? OnAccent : text == null || over ? Soft : Muted, 0.92f);
            centre.X += 11 * Scale;
        }
        if(text != null) draw.AddText(centre - label / 2, ImGui.GetColorU32(ink), text);
        return pressed;
    }

    /// <summary>What ends everything: red while there's something to end.</summary>
    internal static bool StopButton(Vector2 size, bool busy) {
        var at = ImGui.GetCursorScreenPos();
        var pressed = ImGui.InvisibleButton("##stopall", size);
        var over = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(at, at + size, ImGui.GetColorU32(busy ? over ? StopHover : Stop : over ? RaisedOver : Raised), Corner);
        const string text = "Stop all";
        draw.AddText(at + (size - ImGui.CalcTextSize(text)) / 2, ImGui.GetColorU32(busy ? White : Muted), text);
        return pressed;
    }

    /// <summary>A button with just its name.</summary>
    internal static bool TextTile(string id, string label, float width, float height, bool lit, Vector4 litColour) =>
        ActionButton("##ttile" + id, null, label, new Vector2(width, height), lit, Accent, Accent);

    /// <summary>Text drawn bigger than the rest.</summary>
    internal static void BigText(ImDrawListPtr draw, Vector2 at, string text, Vector4 colour, float scale) {
        var px = ImGui.GetFontSize() * scale;
        draw.AddText(SharpFonts.For(px), px, at, ImGui.GetColorU32(colour), text);
    }

    internal static void IconText(ImDrawListPtr draw, Vector2 centre, FontAwesomeIcon icon, Vector4 colour, float scale) {
        using(SharpFonts.Icon()) IconDrawn(draw, centre, icon, colour, scale);
    }
    private static void IconDrawn(ImDrawListPtr draw, Vector2 centre, FontAwesomeIcon icon, Vector4 colour, float scale) {
        var text = icon.ToIconString();
        var fontSize = ImGui.GetFontSize() * scale;
        var font = SharpFonts.For(fontSize, true);
        // (centred on the shape itself - its drawn box - not on the character's box: a heart's sits off to one side)
        var at = centre - ImGui.CalcTextSize(text) * scale / 2;
        unsafe {
            var glyph = font.FindGlyph(text[0]);
            if(glyph != null && font.FontSize > 0) {
                var k = fontSize / font.FontSize;
                at = centre - new Vector2(glyph->X0 + glyph->X1, glyph->Y0 + glyph->Y1) * (k / 2);
            }
        }
        draw.AddText(font, fontSize, at, ImGui.GetColorU32(colour), text);
    }

    internal static void Tip(string text) { if(ImGui.IsItemHovered()) PluginTip.Text(text); }

    /// <summary>(After a panel's button: it stands out from the ground by itself.)</summary>
    internal static void PanelOutline(bool lit) { }

    /// <summary>A row of names to choose a page by, the open one underlined. Given back: the one pressed, -1 for none.</summary>
    internal static int Tabs(string id, float width, IReadOnlyList<string> names, int open) {
        var at = ImGui.GetCursorScreenPos();
        var high = ImGui.GetFrameHeight() * 1.15f;
        var draw = ImGui.GetWindowDrawList();
        var pressed = -1;
        draw.AddLine(at + new Vector2(0, high), at + new Vector2(width, high), ImGui.GetColorU32(Line), Scale);
        // (as wide as their names need, what's over shared out)
        var needs = 0f;
        foreach(var name in names) needs += ImGui.CalcTextSize(name).X;
        var spare = (width - needs) / names.Count;
        var x = at.X;
        for(var i = 0; i < names.Count; i++) {
            var text = ImGui.CalcTextSize(names[i]);
            var wide = text.X + spare;
            ImGui.SetCursorScreenPos(new Vector2(x, at.Y));
            if(ImGui.InvisibleButton("##tab" + id + i, new Vector2(MathF.Max(wide, 1), high))) pressed = i;
            var over = ImGui.IsItemHovered();
            draw.AddText(new Vector2(x + spare / 2, at.Y + (high - text.Y) / 2), ImGui.GetColorU32(i == open || over ? Soft : Muted), names[i]);
            if(i == open) draw.AddRectFilled(new Vector2(x, at.Y + high - 2 * Scale), new Vector2(x + wide, at.Y + high + Scale), ImGui.GetColorU32(Accent));
            x += wide;
        }
        ImGui.SetCursorScreenPos(at + new Vector2(0, high + 4 * Scale));
        ImGui.Dummy(Vector2.Zero);
        return pressed == open ? -1 : pressed;
    }

    /// <summary>One to pick out of a list, its name from the left.</summary>
    internal static bool PanelChoice(string label, float width, bool selected, FontAwesomeIcon? icon = null) {
        var size = new Vector2(width, ImGui.GetFrameHeight() * 1.14f);
        if(icon != null) return ActionButton(label, icon, label, size, selected, Accent, Accent);
        var at = ImGui.GetCursorScreenPos();
        var pressed = ActionButton(label, null, null, size, selected, Accent, Accent);
        ImGui.GetWindowDrawList().AddText(at + new Vector2(10 * Scale, (size.Y - ImGui.GetTextLineHeight()) / 2), ImGui.GetColorU32(selected ? OnAccent : Soft), label);
        return pressed;
    }

    internal static void ExpressionNotice(float width, string title, string message) {
        var em = ImGui.GetFontSize();
        var at = ImGui.GetCursorScreenPos();
        var wrap = width - 1.3f * em;
        var size = new Vector2(width, 2.4f * em + ImGui.CalcTextSize(message, false, wrap).Y);
        var draw = ImGui.GetWindowDrawList();
        var accent = Wait;
        draw.AddRectFilled(at, at + size, ImGui.GetColorU32(accent with { W = .14f }), Corner);
        IconText(draw, at + new Vector2(1.1f, 1f) * em, FontAwesomeIcon.ExclamationTriangle, accent, 1f);
        draw.AddText(at + new Vector2(2.1f, .5f) * em, ImGui.GetColorU32(accent), title);
        draw.AddText(ImGui.GetFont(), em, at + new Vector2(.65f, 1.9f) * em, ImGui.GetColorU32(Soft), message, wrap);
        ImGui.Dummy(size);
    }

    internal static void PanelHeading(string text, FontAwesomeIcon icon, float width) {
        var em = ImGui.GetFontSize();
        ImGui.GetWindowDrawList().AddText(ImGui.GetCursorScreenPos() + new Vector2(0, 0.35f * em), ImGui.GetColorU32(Muted), text);
        ImGui.Dummy(new Vector2(width, em * 1.6f));
    }

    /// <summary>A section's heading that folds what's under it away. True: open.
    /// (reserve: room left of the arrow for small buttons of its own - drawn by extras, given that room's top-left)</summary>
    internal static bool PanelFold(string id, string text, FontAwesomeIcon icon, ref bool open, float width, float reserve = 0, Action<Vector2>? extras = null) {
        var em = ImGui.GetFontSize();
        var at = ImGui.GetCursorScreenPos();
        var size = new Vector2(width, em * 1.6f);
        var arrow = 1.6f * em;
        var draw = ImGui.GetWindowDrawList();
        // (the heading and the arrow fold it; the room between them is the extras')
        if(ImGui.InvisibleButton(id, size - new Vector2(reserve + arrow, 0))) open = !open;
        var hovered = ImGui.IsItemHovered();
        ImGui.SetCursorScreenPos(at + new Vector2(width - arrow, 0));
        if(ImGui.InvisibleButton(id + "arrow", new Vector2(arrow, size.Y))) open = !open;
        hovered |= ImGui.IsItemHovered();
        draw.AddText(at + new Vector2(0, .3f * em), ImGui.GetColorU32(open || hovered ? Soft : Muted), text);
        IconText(draw, at + new Vector2(width - .7f * em, .8f * em), open ? FontAwesomeIcon.ChevronDown : FontAwesomeIcon.ChevronRight,
            hovered ? Soft : Muted, .7f);
        if(extras != null) extras(at + new Vector2(width - arrow - reserve, 0));
        ImGui.SetCursorScreenPos(at + new Vector2(0, size.Y));   // (the room after it: as after a heading that doesn't fold)
        ImGui.Dummy(Vector2.Zero);
        return open;
    }

    internal static bool ToolButton(string label, FontAwesomeIcon icon, float width, Vector4 ink,
        bool iconOnly = false, string? hint = null, bool active = false, float high = 0) {
        var show = !iconOnly && ImGui.CalcTextSize(label).X + 30 * Scale <= width;
        var hit = ActionButton(label, icon, show ? label : null, new Vector2(width, MathF.Max(high, ImGui.GetFrameHeight())), active, Accent, Accent);
        if((!show || hint != null) && ImGui.IsItemHovered()) PluginTip.Action(hint ?? label);
        return hit;
    }
}
