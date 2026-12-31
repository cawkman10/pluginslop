using System;
using System.Numerics;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

/// <summary>Versioned GPU-skinned ghost mesh snapshot and reach flag passed to the native overlay renderer.</summary>
internal sealed record NativeGhostGeometry(int Generation, GhostSkinPose Skin, long At = 0, bool OutOfReach = false);
/// <summary>One frame of native ghost preview overlay data including geometry, anchor, tint, and camera transform.</summary>
internal sealed record NativeGhostFrame(NativeGhostGeometry Geometry, Vector3 Anchor, Vector4 Tint, long At, Matrix4x4? Through, Vector3 Eye, bool AtOnce = false) : IOverlayFrame {
    internal const string GhostNoSmoothing = "the game's picture is drawn in a way it can't be put into (multisampled).";
    IOverlayFrame IOverlayFrame.Seen(Matrix4x4 through, Vector3 eye) => this with { Through = through, Eye = eye };
}

/// <summary>Gates and manages the in-picture graphics overlay used by hand previews, smoke, pours, and screen effects.</summary>
internal sealed class GhostPicture(Settings mainConfig, OverlayGate picture, Overlay overlay, Func<bool> loaded) {
    private long nativeGhostWaitingSince;

    /// <summary>Drawing in the game's picture: not turned off, by you or by trouble. (Yours always: the graphics hook asks too.)</summary>
    internal static bool Drawing(Settings settings, OverlayGate gate) => settings.DrawInPicture && gate.Off == null;
    internal static bool Previews(Settings settings) => settings.ShowHandPreview || settings.ShowPosePreview;
    internal bool PictureOn => Drawing(mainConfig, picture);
    internal bool PreviewsOn => Previews(mainConfig);

    internal void HideNativeGhost() {
        nativeGhostWaitingSince = 0;
        overlay.Hide(OverlayLayer.Preview);
    }

    // (from the bone update: the UI counts the failures and tells you)
    internal void OverlayFollowFailed(Exception ex) {
        picture.Report($"the game's picture changed, and its drawing couldn't follow ({ex.Message})");
        Log.Warning(ex, "[overlay] couldn't follow the game's picture");
    }

    /// <summary>It couldn't be drawn, and why. A few times running (or something that won't change): it's off till the next start,
    /// and you're told - there's no other way it's drawn. No setting's touched.</summary>
    /// <param name="sent">What the support log has of it, if <paramref name="why"/> is what an error says.</param>
    internal void GhostTrouble(string why, long now, bool forGood = false, Exception? ex = null, string? sent = null) {
        HideNativeGhost();
        var what = new Instead(why, sent ?? why);
        if(ex != null) why = $"{why} ({ex.Message}).";
        var off = picture.Trouble(why, now, forGood);
        Log.Warning($"[overlay] trouble, {picture.Troubles} of {OverlayGate.TroublesMost}: {what} {ex}{(off ? " Off till the next start." : string.Empty)}");
        if(off) Chat.Print($"[Prim & Proper] Smoke, fireworks and hand previews are off until the next start because they couldn't be drawn: {why} You can turn them back on in the main window.");
    }

    /// <summary>That's off since a crash: said here, so what the crash note has of it needs no lines of its own.</summary>
    internal bool OffAfterCrash => picture.AfterCrash && mainConfig.DrawInPicture;

    /// <summary>(the main window, the settings) that it's off, till when, and a button to have it on now. Why: on hovering.</summary>
    internal void PictureOffNotice(Action<string> tip) {
        if(picture.Off is not { } why || !mainConfig.DrawInPicture) return;
        var crashed = picture.AfterCrash;
        ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 0.75f, 0.4f, 1f));
        ImGui.TextWrapped(crashed ? CrashedNote : TroubleNote);
        ImGui.PopStyleColor();
        if(ImGui.IsItemHovered()) tip(crashed && CrashNote.Now is { Closed.Length: > 0 } crash ? $"{crash.Closed}\n\nTell this if you report a crash." : $"Why: {why}");
        if(ImGui.Button("Turn on now##picture")) {
            Log.Information("[overlay] tried again");
            picture.TryAgain();
            if(crashed && CrashNote.Now is { } told) told.Closed = string.Empty;   // (read, or not wanted)
        }
        if(ImGui.IsItemHovered()) tip("If it goes wrong again, turn off \"Draw in the game's picture\" in Settings under Hands.");
        ImGui.Spacing();
    }
    private const string CrashedNote = "Smoke, fireworks and hand previews are off because of a crash. They'll be back the next time you open the game.",
        TroubleNote = "Smoke, fireworks and hand previews couldn't be drawn. They'll be back the next time you open the game.";

    /// <summary>The drawing in place, or put there. False: not for that, not now - or it's gone wrong, and that's been said.</summary>
    internal bool GhostHostReady(long now, PictureFor who) {
        if(picture.TakeProblem() is { } problem) { GhostTrouble(problem, now, problem == NativeGhostFrame.GhostNoSmoothing, sent: problem == NativeGhostFrame.GhostNoSmoothing ? problem : "an error while drawing."); return false; }
        if(picture.Ask(who, loaded(), mainConfig.DrawInPicture, PreviewsOn, now) != OverlayGate.Answer.Yes) return false;
        if(overlay.Up) return true;
        try {
            if(overlay.Start()) { Log.Information($"[overlay] drawing hooks made, for: {who}"); return true; }
            picture.RestTill(now + 1000);   // (the game's own not ready yet)
        } catch(Exception ex) { GhostTrouble("failed to initialize renderer", now, ex: ex); }
        return false;
    }

    /// <summary>That's the ghost there from now on, with the camera it's seen through.</summary>
    internal void ShowGhost(OverlayLayer layer, NativeGhostGeometry geometry, Vector3 anchor, Vector4 tint, long now, bool atOnce = false) {
        if(CameraPosition(out var eye)) overlay.Show(layer, new NativeGhostFrame(geometry, anchor, tint, now, OverlayView(), eye, atOnce));
        else overlay.Hide(layer);
    }

    internal bool NativeGhostTimedOut(long now, long lastDraw) {
        // Allow hook warmup, then stop preparing meshes if the game never draws one.
        if(now - lastDraw < 150) nativeGhostWaitingSince = 0;
        else if(nativeGhostWaitingSince == 0) nativeGhostWaitingSince = now;
        return nativeGhostWaitingSince != 0 && now - nativeGhostWaitingSince >= 500;
    }
}
