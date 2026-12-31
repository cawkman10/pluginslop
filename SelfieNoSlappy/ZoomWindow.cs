using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using static PhoneSelfie.Look;

namespace PhoneSelfie;

// The windows' resizing: drag a window's edge or corner and everything in it - text, buttons, sliders, spacing - grows or
// shrinks with it, its shape kept; nothing's ever cut off. How big each was made is kept for next time.
internal static class WindowScale {
    /// <summary>How much bigger than as it comes the window being drawn right now is (1 outside one).</summary>
    private static float uiZoom = 1f;
    /// <summary>The UI's scale for what's being drawn now: Dalamud's own, times the window's.</summary>
    internal static float UiScale => Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale * uiZoom;
}
