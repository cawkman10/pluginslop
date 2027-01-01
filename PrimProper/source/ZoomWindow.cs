using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using static GrabbySlappy.Look;

namespace GrabbySlappy;

// The windows' resizing: drag a window's edge or corner and everything in it - text, buttons, sliders, spacing - grows or
// shrinks with it, its shape kept; nothing's ever cut off. How big each was made is kept for next time.
internal static class WindowScale {
    /// <summary>How much bigger than as it comes the window being drawn right now is (1 outside one).</summary>
    private static float uiZoom = 1f;
    /// <summary>The UI's scale for what's being drawn now: Dalamud's own, times the window's.</summary>
    internal static float UiScale => Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale * uiZoom;

    /// <summary>Returns the previous zoom to put back after drawing.</summary>
    internal static float SetZoom(float zoom) {
        var was = uiZoom;
        uiZoom = zoom;
        return was;
    }

    internal readonly struct WindowZoom(float zoom) : IDisposable {
        private readonly float was = SetZoom(zoom);
        public void Dispose() => SetZoom(was);
    }
}

// Dragging a window's edge or corner: ImGui's own resize bent onto the window's shape and held between its smallest and
// biggest zoom, so the frame stays round what's drawn (it used to follow the mouse into empty space and jump back on
// release). Near the size it comes, it catches there.
internal static unsafe class ZoomDrag {

    /// <summary>Ctrl + the mouse wheel over the window: a notch a tenth bigger or smaller, landing on whole tenths.</summary>
    public static bool Wheel(ref float zoom, float least, float most, bool? hovered = null) {
        var io = ImGui.GetIO();
        if(!io.KeyCtrl || io.MouseWheel == 0 || !(hovered ?? ImGui.IsWindowHovered(ImGuiHoveredFlags.ChildWindows))) return false;
        var tenths = io.MouseWheel > 0 ? MathF.Floor(zoom * 10f + 0.01f) + 1f : MathF.Ceiling(zoom * 10f - 0.01f) - 1f;
        var next = Math.Clamp(tenths / 10f, least, most);
        if(MathF.Abs(next - zoom) < 0.001f) return false;
        zoom = next;
        return true;
    }
}

// (the small windows: no longer zoomed with their size - text and buttons keep Dalamud's size, the window as its flags
// say: auto-sized ones just big enough for what's in them)
/// <summary>Base ImGui window for compact plugin panels applying PanelStyle and fixed control width without scaling.</summary>
internal abstract class ZoomWindow : Window {
    /// <param name="whole">Folded up to its title only for as long as it's there: whenever it comes up, all of it does.</param>
    protected ZoomWindow(string name, ImGuiWindowFlags flags = ImGuiWindowFlags.None, bool whole = false) : base(name, flags) {
        if(whole) (Collapsed, CollapsedCondition) = (false, ImGuiCond.Appearing);
    }

    /// <summary>What's in the window.</summary>
    protected abstract void DrawBody();

    // (fields as wide as they were, not 65% of the window)
    public sealed override void Draw() {
        using var controls = new PanelStyle();
        ImGui.PushItemWidth(ImGui.GetFontSize() * 16f);
        try { DrawBody(); } finally { ImGui.PopItemWidth(); }
    }
}
