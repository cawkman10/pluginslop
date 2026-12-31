using System;
using System.Collections.Generic;
using System.Numerics;
using Ape.Posing;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace GrabbySlappy;

// Where the palm goes, by what's held.
// ---------------------------------------------------------------- breast / butt grips, from the example poses
// (example poses: a character grabbing herself). Stored for the LEFT part
// (mirrored for the right one) in the body frame: X = the body's left, Y = up, Z = forward. The palm's spot is
// measured from the part's bone in spine lengths (j_kosi to j_kubi), so it fits any size.
// Joints: each finger joint's direction in the hand frame (F, N, S) of a right hand (mirrored for the left).
internal sealed record PartGrip(float Width, Vector3 Offset, Vector3 Palm, Vector3 Fingers, Vector3 OthersFingers,
    (string Joint, string Next, Vector3 Way)[] Joints, Vector3 Elbow);   // Elbow: which way it bends (body frame), on yourself

internal sealed unsafe partial class HandPoser {

    private static readonly PartGrip BreastGrip = new(0.4533f,
        new(0.1699f, -0.1192f, 0.4197f), new(-0.416f, 0.54f, -0.731f), new(-0.671f, 0.361f, 0.648f),
        new(0f, 1f, 0f),   // someone else's: your fingers point up her chest (you're in front of her)
        new (string, string, Vector3)[] {
            ("j_hito_a", "j_hito_b", new(0.721f, 0.653f, 0.231f)), ("j_hito_b", "iv_hito_c", new(0.266f, 0.959f, 0.103f)),
            ("j_naka_a", "j_naka_b", new(0.729f, 0.649f, 0.218f)), ("j_naka_b", "iv_naka_c", new(0.265f, 0.963f, 0.054f)),
            ("j_kusu_a", "j_kusu_b", new(0.738f, 0.647f, 0.19f)), ("j_kusu_b", "iv_kusu_c", new(0.242f, 0.969f, -0.053f)),
            ("j_ko_a", "j_ko_b", new(0.721f, 0.673f, 0.162f)), ("j_ko_b", "iv_ko_c", new(0.34f, 0.939f, -0.056f)),
            ("j_oya_a", "j_oya_b", new(0.76f, 0.326f, -0.563f)),
        }, new(0.436f, -0.516f, -0.737f));

    private static readonly PartGrip ButtGrip = new(0.4533f,
        new(0.108f, -0.232f, -0.075f), new(-0.141f, 0.989f, -0.036f), new(-0.254f, -0.001f, 0.967f),
        new(0f, -1f, 0f),   // someone else's: your fingers point down their cheek
        new (string, string, Vector3)[] {
            ("j_hito_a", "j_hito_b", new(0.985f, 0.149f, -0.092f)), ("j_hito_b", "iv_hito_c", new(0.864f, 0.496f, -0.084f)),
            ("j_naka_a", "j_naka_b", new(0.993f, 0.119f, 0.029f)), ("j_naka_b", "iv_naka_c", new(0.73f, 0.683f, 0.027f)),
            ("j_kusu_a", "j_kusu_b", new(0.992f, 0.087f, 0.093f)), ("j_kusu_b", "iv_kusu_c", new(0.754f, 0.653f, 0.079f)),
            ("j_ko_a", "j_ko_b", new(0.988f, 0.128f, 0.092f)), ("j_ko_b", "iv_ko_c", new(0.79f, 0.608f, 0.082f)),
            ("j_oya_a", "j_oya_b", new(0.759f, 0.339f, -0.556f)),
        }, new(0.307f, -0.896f, -0.318f));

    /// <summary>Hands only grab these (the rest: the normal grab).</summary>
    /// <summary>The penis grip made for the arm: as you've set it - always for a stroking hand (a hand DPS), so it's
    /// the same on every screen whatever each one's own setting.</summary>
    private bool AdaptiveGrip(HandHold hold) => config.PenisAdaptiveGrip || hold.Stroking;
}
