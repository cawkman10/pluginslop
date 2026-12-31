using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

/// <summary>Our windows, open with the mouse somewhere else: drawn anew some twenty times a second (forty, while something on them moves), and in the
/// frames between just as they were drawn last.
/// (ImGui keeps what each was drawn with till it's begun again: it only has to be told that it's still there. Its newer versions do the same themselves -
/// ImGuiWindowRefreshFlags.) The mouse moving on one, a key typed, a popup, anything held: every frame, as ever.</summary>
/// <param name="state">Which there are: another number for others. 0: none.</param>
/// <param name="live">Something on them goes by every frame though the mouse is elsewhere: a key being set.</param>
internal sealed unsafe class HeldWindows(Func<ulong> state, Func<bool>? live = null) {
    internal HeldWindows(WindowSystem windows, Func<bool> live) : this(() => Which(windows), live) { }

    internal const double Often = .05, Seldom = .2, Moving = .02;  // (s: nothing on them moves, the plugin on or off - or something does)
    private const double Rested = .3;                              // (s without a move of the mouse, a click or a turn of its wheel: one it's on may be left as it is, too)
    /// <summary>How often they're drawn anew, nothing on them moving.</summary>
    internal double Every { private get; set; } = Often;
    /// <summary>Something on them goes by every frame.</summary>
    internal bool Live => live?.Invoke() == true;
    private Vector2 mouseAt;
    private long mouseMoved;
    private const float Near = 12;                                 // (px round a window: the mouse is about to be on it)
    private readonly List<nint> held = new();
    private long drawnAt;
    private ulong openThen = ulong.MaxValue;
    private int steady;
    private ulong picture;
    private bool alone, still;                                            // (drawn anew, it came out the same: nothing on them moves)

    /// <summary>Drawn - or left as they are.</summary>
    /// <param name="draw">All of them, anew.</param>
    internal void Draw(Action draw) {
        var before = UiTidy.Drawn();
        if(!Kept()) Anew(draw);
        Drew = UiTidy.Drawn() - before;
    }
    /// <summary>What of the frame's was theirs (UiTidy.Drawn).</summary>
    internal int Drew { get; set; }

    /// <summary>Left as they are, for this frame too. False: they're to be drawn. (None open: that's all there is to it.)</summary>
    internal bool Kept() {
        var open = state();
        if(open == 0 && held.Count == 0) return true;
        return open == openThen && steady > 4 && alone && held.Count > 0 && Stopwatch.GetElapsedTime(drawnAt).TotalSeconds < (still ? Every : Moving) && Keep(ImGui.GetCurrentContext());
    }

    private void Anew(Action draw) {
        var ui = ImGui.GetCurrentContext();
        var open = state();
        steady = open == openThen ? steady + 1 : 0;
        openThen = open;
        held.Clear();
        int from = ui.WindowsActiveCount, over = Over();
        pictures.Clear();
        SharpFonts.HoldDalamuds();                                 // (its letters are in what's kept)
        var others = drawing;
        drawing = this;
        try { draw(); } finally { drawing = others; }
        drawnAt = Stopwatch.GetTimestamp();
        for(var i = 0; i < ui.Windows.Size; i++) if(ui.Windows[i] is var window && window.Active && window.BeginOrderWithinContext >= from) held.Add((nint)window.Handle);
        var now = 14695981039346656037ul;
        foreach(var at in held) Adds(ref now, ((ImGuiWindow*)at)->DrawList);
        // (something over them all isn't kept: that's begun anew every frame)
        (still, alone, picture) = (now == picture, over == Over(), now);
    }

    private static int Over() => ImGui.GetForegroundDrawList().VtxBuffer.Size * 31 + ImGui.GetBackgroundDrawList().VtxBuffer.Size;

    private static void Adds(ref ulong sum, ImDrawList* list) {
        const ulong by = 0x9E3779B97F4A7C15;
        var at = (ulong*)list->VtxBuffer.Data;
        var left = list->VtxBuffer.Size * sizeof(ImDrawVert) / 8;
        ulong a = sum, b = sum ^ by;
        for(; left >= 2; left -= 2, at += 2) { a = BitOperations.RotateLeft(a ^ at[0], 29) * by; b = BitOperations.RotateLeft(b ^ at[1], 31) * by; }
        if(left > 0) a = BitOperations.RotateLeft(a ^ *at, 29) * by;
        sum = (a ^ BitOperations.RotateLeft(b, 17)) * by + (ulong)list->CmdBuffer.Size;
    }

    /// <summary>A bit for each.</summary>
    private static ulong Which(WindowSystem windows) {
        var (open, bit) = (0ul, 1ul);
        foreach(var window in windows.Windows) { if(((Window)window).IsOpen) open |= bit; bit = BitOperations.RotateLeft(bit, 1); }
        return open;
    }

    // (Dalamud's pictures are only good for the frame they're asked for in: each on them is asked for again in the frames they're kept in)
    private readonly List<(ISharedImmediateTexture Picture, ImTextureID Handle)> pictures = new();
    [ThreadStatic] private static HeldWindows? drawing;

    /// <summary>A picture, to be drawn now.</summary>
    internal static IDalamudTextureWrap Shown(ISharedImmediateTexture picture) {
        var wrap = picture.GetWrapOrEmpty();
        if(drawing is { } its && !its.pictures.Contains((picture, wrap.Handle))) its.pictures.Add((picture, wrap.Handle));
        return wrap;
    }

    private bool SamePictures() {
        foreach(var (picture, handle) in pictures) if(picture.GetWrapOrEmpty().Handle != handle) return false;
        return true;
    }

    private static bool Released(ImGuiIOPtr io) {
        for(var i = 0; i < 5; i++) if(ImGui.IsMouseReleased((ImGuiMouseButton)i)) return true;
        return false;
    }

    private bool Keep(ImGuiContextPtr ui) {
        if(live?.Invoke() == true || ui.ActiveId != 0 || ui.OpenPopupStack.Size > 0 || !ui.MovingWindow.IsNull) return false;
        var io = ImGui.GetIO();
        var mouse = io.MousePos;
        var busy = io.MouseWheel != 0 || io.MouseWheelH != 0 || ImGui.IsAnyMouseDown() || Released(io);
        if(busy || mouse != mouseAt) (mouseAt, mouseMoved) = (mouse, Stopwatch.GetTimestamp());
        if(io.WantTextInput || busy) return false;
        var rested = still && !io.NavActive && Stopwatch.GetElapsedTime(mouseMoved).TotalSeconds > Rested;
        var main = ui.Viewports[0];
        foreach(var at in held) {
            var window = (ImGuiWindow*)at;
            // (dragged out of the game's window, docked, or only just there: ImGui does more for those than draw them)
            if(window->ViewportOwned != 0 || window->DockNode != null || window->Viewport != main.Handle || window->LastFrameActive != ui.FrameCount - 1 || window->Appearing != 0 ||
               window->HiddenFramesCanSkipItems > 0 || window->HiddenFramesCannotSkipItems > 0 || window->HiddenFramesForRenderOnly > 0) return false;
            if(window->Flags.HasFlag(ImGuiWindowFlags.NoInputs) && window->Size.X >= io.DisplaySize.X * .9f && window->Size.Y >= io.DisplaySize.Y * .9f) continue;   // (one over all of the screen, only drawn on)
            Vector2 least = window->OuterRectClipped.Min - new Vector2(Near), most = window->OuterRectClipped.Max + new Vector2(Near);
            if(!rested && mouse.X >= least.X && mouse.Y >= least.Y && mouse.X <= most.X && mouse.Y <= most.Y) return false;
        }
        if(!SamePictures()) return false;
        foreach(var at in held) {
            var window = (ImGuiWindow*)at;
            window->Active = 1;
            window->LastFrameActive = ui.FrameCount;
            window->BeginOrderWithinContext = (short)ui.WindowsActiveCount++;   // (the order they were begun in)
        }
        return true;
    }
}
