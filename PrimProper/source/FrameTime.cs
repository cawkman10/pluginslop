using System;
using System.Diagnostics;

namespace GrabbySlappy;

// The time everybody goes by, and chance. Used by name alone (Globals.cs).
internal static class FrameTime {
    internal static readonly Stopwatch clock = Stopwatch.StartNew();
    internal static readonly Random random = new();
    private static double lastStep;

    /// <summary>How long the last frame took (seconds): 0.05 at most, for what moves by it - and as long as it really was, a second at most.</summary>
    internal static float lastDt { get; private set; }
    internal static float lastDtReal { get; private set; }

    private static double lastDrawn;
    private static float bonesDt;
    /// <summary>How long it took from the frame before to this one, whatever's worked out in it (s, .1 at most).</summary>
    internal static float FrameDt { get; private set; }

    /// <summary>(As our windows are drawn, every frame) lastDt's from the last time till now, here: bones aren't worked out in every frame.</summary>
    internal static void Drawing() {
        var now = clock.Elapsed.TotalSeconds;
        (lastDt, lastDtReal, FrameDt, lastDrawn) = ((float)Math.Clamp(now - lastDrawn, 0, 0.05), (float)Math.Clamp(now - lastDrawn, 0, 1), (float)Math.Clamp(now - lastDrawn, 0, .1), now);
    }
    /// <summary>(Before a part of the windows' side) how long it is since that was last run: not every one is every frame.</summary>
    internal static void Since(float dt) => lastDt = Math.Clamp(dt, 0, .05f);

    /// <summary>For what goes on with the bones though it's done among the windows: run once for each time they're worked out, by the time that took.</summary>
    internal static Action WithBones(Action run) {
        double ranAt = 0;
        return () => {
            var now = clock.Elapsed.TotalSeconds;
            if(!Between.Solved && now - ranAt < .05) return;
            var drawing = lastDt;
            lastDt = ranAt > 0 && !Between.Solved ? (float)Math.Clamp(now - ranAt, 0, .05) : bonesDt;
            ranAt = now;
            try { run(); } finally { lastDt = drawing; }
        };
    }

    /// <summary>(Bone update, once) The next frame begins.</summary>
    internal static void Next() {
        var now = clock.Elapsed.TotalSeconds;
        lastDt = (float)Math.Clamp(now - lastStep, 0, 0.05);
        lastDtReal = (float)Math.Clamp(now - lastStep, 0, 1);
        lastStep = now;
        bonesDt = lastDt;
    }
}
