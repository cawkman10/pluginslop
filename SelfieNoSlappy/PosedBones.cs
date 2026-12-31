using System.Collections.Generic;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace PhoneSelfie;

// A bone posed over what the game has there, each frame anew: a mouth, a throat, a hole, the clit. The game doesn't pose
// everybody in each frame (far away, paused). What's still there from us isn't posed on top of then, but from where the game
// had it. What we wrote is noted for that, and how it was drawn: another plugin may have changed it after us (Customize+).
internal static unsafe class PosedBones {
    private static readonly WrittenOn<hkQsTransformf> drawn = new();
    // (each written this frame: how it's drawn is taken once the frame's rendered)
    private static readonly HashSet<(nint Pose, int Bone)> writtenNow = new();

    /// <summary>(Render, after the game's own - every plugin done with the bones.) Those we wrote this frame, as they're drawn.</summary>
    internal static void Drawn() {
        foreach(var (p, bone) in writtenNow) {
            var pose = (hkaPose*)p;
            if(PeekModel(pose, bone, out var now)) drawn[pose, bone] = now;
        }
        writtenNow.Clear();
    }
}
