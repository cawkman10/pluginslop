using System;
using System.Numerics;
using Ape.Posing;

namespace PhoneSelfie;

/// <summary>The little there always is in an arm that holds something: it sways, it's behind when the body moves, it goes a little
/// with what the animation does with it, and now and then it does something. All from one number and the time: a pair sees the
/// same.</summary>
internal sealed class PropLife(uint seed) {
    /// <summary>The body this moment. Shoulder: where it is (world, metres of this arm). Chest: its turn (world). Arm: the hand as
    /// the animation has it, off the shoulder (own frame).</summary>
    internal readonly record struct Body(Vector3 Shoulder, Quaternion Chest, Vector3 Arm, double Time, float Fill = 0, float Outward = 1);
    private const float D = MathF.PI / 180;

    /// <summary>All of it, 0 to 2: a setting.</summary>
    internal float Much = 1;
    /// <summary>None of it for now (something's being done with it): let go of, and taken up again, bit by bit.</summary>
    internal bool Calm;

    private Vector3 off, offBy, turned, turnedBy, wasAt, wasBy, slow, went;
    private Quaternion wasChest = Quaternion.Identity;
    private bool known;
    private double time;
    private float fill, step, stirs;

    private static Vector3 Limited(Vector3 v, float most) { var l = v.Length(); return l < 1e-6f ? v : v * (most * MathF.Tanh(l / most) / l); }

    internal void Step(float dt, in Body b) {
        dt = Math.Clamp(dt, .001f, .05f);
        step = dt;
        (time, fill) = (b.Time, b.Fill);
        stirs = Math.Clamp(stirs + (Calm ? -dt / .3f : dt / .6f), 0, 1);
        var back = Quaternion.Inverse(b.Chest);
        var outward = b.Outward;
        Vector3 Own(Vector3 v) { v = Vector3.Transform(v, back); return v with { X = v.X * outward }; }
        if(!known || Vector3.Distance(b.Shoulder, wasAt) > .5f) { known = true; wasAt = b.Shoulder; wasBy = default; wasChest = b.Chest; slow = b.Arm; off = offBy = turned = turnedBy = went = default; return; }
        // behind when the body moves: a weight on a spring, as a relaxed arm is (1.6 swings a second, soon still)
        var by = (b.Shoulder - wasAt) / dt;
        var pull = Limited(Own(by - wasBy) / dt, 9);
        (wasAt, wasBy) = (b.Shoulder, by);
        const float w = MathF.Tau * 1.6f, still = .55f;
        offBy += (-pull * .55f - off * (w * w) - offBy * (2 * still * w)) * dt;
        off += offBy * dt;
        var turn = Quaternion.Normalize(b.Chest * Quaternion.Inverse(wasChest));
        if(turn.W < 0) turn = -turn;
        wasChest = b.Chest;
        // (a turn's a pseudo-vector: mirrored for the other arm, its y and z go the other way, not its x)
        var spun = Vector3.Transform(new Vector3(turn.X, turn.Y, turn.Z) * 2, back);
        if(b.Outward < 0) spun = new Vector3(spun.X, -spun.Y, -spun.Z);
        turned -= Limited(spun, .2f) * .6f;
        turnedBy += (-turned * (w * w) - turnedBy * (2 * still * w)) * dt;
        turned += turnedBy * dt;
        // what the animation does with the arm: a little of it - not where it holds it, only how it moves it
        slow += (b.Arm - slow) * (1 - MathF.Exp(-dt / 1.2f));
        went += (Limited((b.Arm - slow) * .16f, .035f) - went) * (1 - MathF.Exp(-dt / .12f));
    }

    /// <summary>All of it as the hand's own: how far it goes (metres of this arm), how it's turned. (own frame)</summary>
    internal (Vector3 Move, Vector3 Spin) Loose() {
        var much = Much * stirs * stirs * (3 - 2 * stirs);
        if(much <= 0) return default;
        var sway = new Vector3(Wave(0) * .010f, Wave(1) * .009f + Wave(3) * .005f, Wave(3) * .008f + Wave(7) * .004f);
        return ((Limited(off + went, .045f) * .8f + sway) * much, (Limited(turned, 9 * D) * .8f + new Vector3(Wave(5) * 2.2f, Wave(4) * 2.6f, Wave(6) * 1.5f) * D) * much);
    }

    private float Wave(int n) {
        // (three slow waves that never line up)
        float Part(int k) { var h = Hash(n * 7 + k); return MathF.Sin((float)(time % 100000 * MathF.Tau * (.07 + .06 * k + .03 * (h & 1023) / 1023.0)) + (h >> 10 & 1023) * .00614f); }
        return (Part(0) * .5f + Part(1) * .32f + Part(2) * .18f);
    }
    private uint Hash(int n) { var h = seed * 2654435761u ^ (uint)n * 2246822519u; h ^= h >> 15; h *= 3266489917u; return h ^ h >> 13; }
}
