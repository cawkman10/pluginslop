using System;
using System.Collections.Generic;
using System.Numerics;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace GrabbySlappy;

/// <summary>A tail in somebody's hand goes where that has it, bent along its length; let go of, or slapped, it swings and settles.</summary>
internal sealed unsafe class TailTugs(HandFrame handFrame) {
    private static readonly string[][] Chains = { new[] { "n_sippo_a", "n_sippo_b", "n_sippo_c", "n_sippo_d", "n_sippo_e" }, new[] { "j_sippo_a", "j_sippo_b", "j_sippo_c", "j_sippo_d", "j_sippo_e" } };
    private const float Holds = 14, Swings = 2.1f * MathF.Tau, Dies = .16f;   // (how quickly it's at the hand, 1/s; let go of: how fast it swings, how soon that's over)
    private const float TurnMost = 50 * MathF.PI / 180;                        // (a joint, off how the animation has it)

    private sealed class Tug { public float T; public Vector3? Goal; public bool Held, Pulls; public Vector3 Off, Speed; }
    private readonly Dictionary<nint, Tug> tugs = ByAddress.Map<Tug>();

    internal bool Any => tugs.Count > 0;
    /// <summary>One that's swinging, or on its way to where it's pulled.</summary>
    internal bool Lively { get { foreach(var tug in tugs.Values) if(!tug.Held || tug.Pulls || tug.Speed.LengthSquared() > .03f * .03f) return true; return false; } }
    internal void Clear() => tugs.Clear();

    private static int[]? ChainOf(Body body, hkaPose* pose) => ChainOf(body, pose, out _);
    private static int[]? ChainOf(Body body, hkaPose* pose, out string[] names) {
        var rig = Skeletons.Of(pose);
        var its = rig.Tail ??= Found(body, pose);
        names = its.Names;
        return its.Links;
    }
    private static (int[]? Links, string[] Names) Found(Body body, hkaPose* pose) {
        var names = Array.Empty<string>();
        foreach(var one in Chains) {
            names = one;
            var links = Array.ConvertAll(names, name => BoneIndex(body, pose, name));
            var many = Array.FindIndex(links, b => b < 0);
            if(many is < 0 or >= 3) return (many < 0 ? links : links[..many], names);
        }
        return (null, names);
    }

    /// <summary>Where along a tail a spot is, as it is now (their model space): 0 its root, 1 its tip. Null: they've no tail to take hold of.</summary>
    internal (float T, Vector3 At, Vector3 Along, string Bone)? Spot(nint who, Vector3? near, float t = 0) {
        var pose = Pose(who, out _);
        if(pose == null || pose->ModelInSync == 0) return null;
        var body = HandBody(who);
        if(ChainOf(body, pose, out var names) is not { } links) return null;
        Span<Vector3> at = stackalloc Vector3[links.Length];
        for(var i = 0; i < links.Length; i++) if(!Read(pose, links[i], out at[i], out _)) return null;
        var length = 0f;
        for(var i = 1; i < at.Length; i++) length += Vector3.Distance(at[i - 1], at[i]);
        if(length < .02f) return null;
        if(near is { } spot) {
            var (least, gone) = (float.MaxValue, 0f);
            for(var i = 1; i < at.Length; i++) {
                var way = at[i] - at[i - 1];
                var far = way.Length();
                var on = far < 1e-5f ? 0 : Math.Clamp(Vector3.Dot(spot - at[i - 1], way) / (far * far), 0, 1);
                if(Vector3.DistanceSquared(at[i - 1] + way * on, spot) is var off && off < least) (least, t) = (off, (gone + on * far) / length);
                gone += far;
            }
        }
        t = Math.Clamp(t, .22f, .97f);   // (never at its root)
        var left = t * length;
        for(var i = 1; i < at.Length; i++) {
            var far = Vector3.Distance(at[i - 1], at[i]);
            if(left <= far || i == at.Length - 1) return (t, Vector3.Lerp(at[i - 1], at[i], far < 1e-5f ? 0 : MathF.Min(left / far, 1)), SafeNormal(at[i] - at[i - 1], -Vector3.UnitY), names[i - 1]);
            left -= far;
        }
        return null;
    }

    /// <summary>(Before all that's held is told of)</summary>
    internal void Free() { foreach(var tug in tugs.Values) tug.Held = false; }
    /// <summary>(Each frame it's held) that spot of it goes there. Null: as it hangs, in the hand.</summary>
    internal void Hold(nint who, float t, Vector3? goal) {
        if(!tugs.TryGetValue(who, out var tug)) tugs[who] = tug = new();
        (tug.T, tug.Pulls, tug.Goal, tug.Held) = (t, goal != tug.Goal, goal, true);
    }
    /// <summary>Knocked that way (their model space, m/s).</summary>
    internal void Knock(nint who, float t, Vector3 by) {
        if(!tugs.TryGetValue(who, out var tug)) tugs[who] = tug = new() { T = t };
        tug.Speed += by;
    }

    /// <summary>(The bone update, before the hands.)</summary>
    internal void Apply() {
        if(tugs.Count == 0) return;
        using var lent = Spare.List(tugs, out var now);
        foreach(var (who, tug) in now) { if(!Presence.Has(who) || !Bend(who, tug)) tugs.Remove(who); }
    }

    private bool Bend(nint who, Tug tug) {
        var pose = Pose(who, out _);
        if(pose == null || pose->ModelInSync == 0) return false;
        var body = HandBody(who);
        if(ChainOf(body, pose) is not { } links) return false;
        using var lentTouched = Spare.Bones(out BoneSet touched);
        using var lentStarts = Spare.Bones(out BoneMap<hkQsTransformf> starts);
        foreach(var index in Subtree(body, pose, links[0])) {
            var bone = BoneAt(pose, index, hkaPose.PropagateOrNot.DontPropagate);
            if(bone == null) continue;
            var start = handFrame.StartAfterHands(body, who, index, *bone);
            *bone = start;
            starts[index] = start;
        }
        if(Spot(who, null, tug.T) is not { } rest) return false;
        var dt = Math.Clamp(lastDt, .0005f, .05f);
        var held = tug.Held;
        if(held) {
            var to = tug.Goal is { } goal ? goal - rest.At : Vector3.Zero;
            var next = Vector3.Lerp(tug.Off, to, 1 - MathF.Exp(-dt * Holds));
            (tug.Speed, tug.Off) = (Vector3.Lerp(tug.Speed, (next - tug.Off) / dt, .4f), next);
            if(tug.Speed.Length() is > 2.5f and var fast) tug.Speed *= 2.5f / fast;
        } else for(var i = 0; i < 4; i++) {
            tug.Speed += (-tug.Off * (Swings * Swings) - tug.Speed * (2 * Dies * Swings)) * (dt / 4);
            tug.Off += tug.Speed * (dt / 4);
        }
        if(!float.IsFinite(tug.Off.LengthSquared())) return false;
        var over = !held && tug.Off.Length() < .002f && tug.Speed.Length() < .02f;
        if(!over && tug.Off.Length() > .001f) Reach(body, pose, links, rest.At, rest.At + tug.Off, touched);
        foreach(var (index, start) in starts) {
            var bone = BoneAt(pose, index, hkaPose.PropagateOrNot.DontPropagate);
            if(bone != null) handFrame.RememberAfterHands(body, who, index, start, *bone, touched.Contains(index));
        }
        return !over;
    }

    /// <summary>Its links turned, the furthest out first, till that spot of it's there or as near as it gets.</summary>
    private static void Reach(Body body, hkaPose* pose, int[] links, Vector3 from, Vector3 to, BoneSet touched) {
        // (the spot, as the link it's on has it)
        var on = 0;
        for(var i = 1; i < links.Length; i++) if(Read(pose, links[i], out var at, out _) && Read(pose, links[0], out var root, out _) && Vector3.Distance(at, root) < Vector3.Distance(from, root) - .005f) on = i; else break;
        if(!Read(pose, links[on], out var onAt, out var onTurn)) return;
        var own = Vector3.Transform(from - onAt, Quaternion.Inverse(onTurn));
        Span<float> turned = stackalloc float[links.Length];
        for(var round = 0; round < 6; round++) {
            for(var i = on; i >= 0; i--) {
                if(!Read(pose, links[on], out onAt, out onTurn) || !Read(pose, links[i], out var pivot, out _)) return;
                var spot = onAt + Vector3.Transform(own, onTurn);
                if(Vector3.Distance(spot, to) < .003f) return;
                Vector3 a = spot - pivot, b = to - pivot;
                if(a.Length() < .01f || b.Length() < .005f) continue;
                (a, b) = (Vector3.Normalize(a), Vector3.Normalize(b));
                var axis = Vector3.Cross(a, b);
                if(axis.Length() < 1e-5f) continue;
                var by = MathF.Min(MathF.Acos(Math.Clamp(Vector3.Dot(a, b), -1, 1)) * .55f, TurnMost - turned[i]);
                if(by <= .0005f) continue;
                turned[i] += by;
                RotateSubtree(body, pose, links[i], pivot, Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), by), touched);
            }
        }
    }

    /// <summary>What a tail hangs from, for what pairs are told of where it's held (as the original has it).</summary>
    internal static bool Base(nint who, out Vector3 at, out Quaternion turn) {
        (at, turn) = (default, Quaternion.Identity);
        var pose = Pose(who, out _);
        if(pose == null || pose->Skeleton == null) return false;
        var body = HandBody(who);
        if(ChainOf(body, pose) is not { } links || links[0] >= pose->Skeleton->ParentIndices.Length) return false;
        int parent = pose->Skeleton->ParentIndices[links[0]];
        if(!PeekModel(pose, parent, out var bone)) return false;
        (at, turn) = (ToVector(bone.Translation), Quaternion.Normalize(TurnOf(bone)));
        return float.IsFinite(at.LengthSquared() + turn.W);
    }
}

internal sealed partial class Rig {
    internal (int[]? Links, string[] Names)? Tail;                         // (TailTugs)
}
