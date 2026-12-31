using System;
using System.Numerics;
using Ape.Posing;
using FFXIVClientStructs.Havok.Animation.Rig;

namespace GrabbySlappy;

// A slap as an arm does it. The arm's posed on the spot - the hit - and each joint swung back from there: let go in turn, the
// upper arm first, the elbow late, the wrist last. Blended in from the animation while that runs, which is what makes the loop at the
// back. On it a moment, the wrist kicked back, the hand off it, and home. (Worked out with an arm that has weight and strength: Slap logic.)
/// <summary>Speed at the hit (m/s); from the click to it, the strike itself (s); on the skin (s); the wrist kicked back (degrees); home (s); how far
/// round from its own side it comes (degrees).</summary>
internal readonly record struct SlapKind(float Speed, float Takes, float Strike, float Stays, float Kick, float Back, float Round);

/// <summary>One slap: its times and how much of it is on. What the joints do for that is APE's (ArmPlacer.Strike).</summary>
internal sealed class SlapSwing {
    private static readonly SlapKind Usual = new(6, .36f, .11f, .035f, 34, .55f, 11);
    private const float SlapElbow = .42f, SlapWrist = .13f;   // (who does how much of the speed: the upper arm the rest)
    private const float D = MathF.PI / 180;
    private readonly SlapKind kind;
    private float elapsed, after;   // (from the click to the hit, then since the hit)
    private ArmStrike strike;       // (how fast each joint goes at the hit, and how far it can)

    internal bool Hit { get; private set; }
    internal bool Over => Hit && after > kind.Stays + kind.Back;
    private float UntilHit => kind.Takes - elapsed;

    /// <summary>Never twice the same: by the slap's own number, so a pair sees the same one.</summary>
    internal SlapSwing(int id) {
        static float Own(int id, int n) { var h = (uint)id * 2654435761u ^ (uint)n * 2246822519u; h ^= h >> 15; h *= 3266489917u; h ^= h >> 13; return (h & 0xFFFF) / 32767.5f - 1; }
        kind = Usual with { Speed = Usual.Speed * (1 + .08f * Own(id, 1)), Takes = Usual.Takes * (1 + .08f * Own(id, 2)), Round = Usual.Round + 4 * Own(id, 3) };
    }

    /// <summary>Each joint back from the arm on the spot, as APE turns it: before the hit, or after it. How fast each one goes is learned once, from the
    /// first arm that's posed for it - in metres of the arm it was worked out with. The moves are for the upper arm, the forearm and the hand (0, 1, 2).</summary>
    /// <returns>How many there are: none for an arm that can't be read.</returns>
    internal int Moves(in ArmTurns arm, int side, Vector3 palmAt, Vector3 fingers, Vector3 palm, Vector3 outward, Span<ReachMove> moves) {
        if(!strike.Found) strike = ArmPlacer.Strike(arm, palmAt, fingers, palm, outward, kind.Speed, SlapElbow, SlapWrist);
        var (kick, off) = Hit ? Since() : default;
        return ArmPlacer.StrikeMoves(strike, arm, Hit ? default : Before(), off, moves, side: side == 0 ? MotionSide.Left : MotionSide.Right, kick: kick, normal: outward);
    }

    /// <summary>So long before the hit: how far back the wrist, the elbow and the upper arm are (seconds, of the speed each has at the hit), how far
    /// round the arm comes from (radians).</summary>
    private Vector4 Before() {
        var t = MathF.Max(0, UntilHit);
        var s = MathF.Min(t / kind.Strike, 1);
        var wrist = t * MathF.Exp(-(t / .064f) * (t / .064f));
        var elbow = kind.Strike * (1 - MathF.Pow(1 - s, 5)) / 5;
        var upper = kind.Strike * (s - .325f * s * s - .1167f * s * s * s);
        return new(wrist, elbow, upper, kind.Round * D * 1.25f * (1 - MathF.Exp(-(t / .08f) * (t / .08f))));
    }

    /// <summary>So long after it: the wrist kicked back (radians), the hand off the skin (metres).</summary>
    private (float Kick, float Off) Since() {
        var z = MathF.Max(0, after - kind.Stays * .5f);
        return (kind.Kick * D * (z / .035f) * MathF.Exp(1 - z / .035f), .012f * kind.Speed * (1 - MathF.Exp(-MathF.Max(0, after - kind.Stays) / .05f)));
    }

    /// <summary>A moment on. Lands: this frame's the hit, drawn just there whatever the frame rate.</summary>
    internal (float Weight, bool Lands) Step(float dt) {
        if(Hit) {
            after += dt;
            return (1 - SmoothStep(Math.Clamp((after - kind.Stays) / kind.Back, 0, 1)), false);
        }
        elapsed += dt;
        if(elapsed < kind.Takes) return (SmoothStep(Math.Clamp(elapsed / (kind.Takes - .07f), 0, 1)), false);
        // Draw the hit exactly once even when the frame went past it.
        (elapsed, after, Hit) = (kind.Takes, 0, true);
        return (1, true);
    }
}

internal sealed unsafe partial class HandPoser {
    private const float SlapArmLength = .4604f;                              // (the arm it was worked out with, metres)

    /// <summary>(The arm posed on the spot) each joint swung back from there.</summary>
    internal void SwingSlap(Body body, hkaPose* pose, int side, SlapSwing swing, Vector3 outward, Quaternion heading, BoneSet touched) {
        var s = SideName[side];
        ReadOnlySpan<int> arm = [BoneIndex(body, pose, Sided.Bone("j_ude_a_", s)), BoneIndex(body, pose, Sided.Bone("j_ude_b_", s)), BoneIndex(body, pose, Sided.Bone("j_te_", s))];
        if(!Read(pose, arm[0], out var shoulder, out var upper) || !Read(pose, arm[1], out var elbow, out var fore) || !Read(pose, arm[2], out var wrist, out var hand) ||
           !PalmNormal(body, pose, side, out var palm, out var fingers, out var palmAt)) return;
        var length = Vector3.Distance(shoulder, elbow) + Vector3.Distance(elbow, wrist);
        if(!(length > .01f)) return;
        // (any body: as the arm it was worked out with, so much bigger or smaller)
        var size = SlapArmLength / length;
        fingers = SafeNormal(fingers, Vector3.UnitY);
        palm = SafeNormal(palm - fingers * Vector3.Dot(palm, fingers), Vector3.UnitZ);
        Span<ReachMove> moves = stackalloc ReachMove[3];
        var many = swing.Moves(new ArmTurns(heading, shoulder * size, upper, elbow * size, fore, wrist * size, hand), side, palmAt * size, fingers, palm, outward, moves);
        foreach(ref readonly var move in moves[..many])
            if(Read(pose, arm[move.Bone], out var at, out _)) RotateSubtree(body, pose, arm[move.Bone], at, move.Rotation, touched);
    }
}
