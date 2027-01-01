using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace GrabbySlappy;

/// <summary>What the graphics card gets of ours is looked over last of all: a pose of anybody's with a bone that's no number, or thrown far away, goes back to how the
/// game had it, all of it. (Skin stretched over half the world, in every pass there is, can take the driver down - and the game with it.)
/// The bone update's own thread.</summary>
internal static unsafe class BoneGuard {
    private const float Far = 25, FarMore = 400;                  // (metres it may be off where the game had it: somebody carried, a good way ahead of their own feet - CarryPoser.cs; ...and from the middle of the model)
    private const float Big = 30;                                  // (times its size)

    private sealed class Kept { public int Seen, Count; public nint Skeleton; public hkQsTransformf[] Was = []; }
    private static readonly Dictionary<nint, Kept> poses = new();
    private static int round;
    private static bool on;

    /// <summary>How many poses were put back: for the tests, and to be told of.</summary>
    internal static int PutBack { get; private set; }
    internal static string Last { get; private set; } = string.Empty;

    internal static void Begin() { round++; on = true; Between.Anew(); }

    /// <summary>A pose's about to be changed.</summary>
    internal static void Touch(hkaPose* pose) {
        if(!on || !OnBoneThread) return;
        ref var kept = ref CollectionsMarshal.GetValueRefOrAddDefault(poses, (nint)pose, out _);
        kept ??= new();
        if(kept.Seen == round) return;
        var count = pose->ModelPose.Length;
        if(kept.Was.Length < count) kept.Was = new hkQsTransformf[count];
        (kept.Seen, kept.Count, kept.Skeleton) = (round, count, (nint)pose->Skeleton);
        new ReadOnlySpan<hkQsTransformf>(pose->ModelPose.Data, count).CopyTo(kept.Was);
    }

    /// <summary>It's put back to how the game had it: that's what it goes back to if it goes wrong, not what we'd drawn.</summary>
    internal static void Had(hkaPose* pose) {
        if(on && OnBoneThread && poses.TryGetValue((nint)pose, out var kept) && kept.Seen == round && kept.Count == pose->ModelPose.Length)
            new ReadOnlySpan<hkQsTransformf>(pose->ModelPose.Data, kept.Count).CopyTo(kept.Was);
    }

    /// <summary>All of it's posed. Null: all of it's fine. Else what was wrong first.</summary>
    internal static string? End() {
        on = false;
        string? wrong = null;
        List<nint>? gone = null;
        foreach(var (at, kept) in poses) {
            if(kept.Seen != round) { if(round - kept.Seen > 600) (gone ??= new()).Add(at); continue; }
            var pose = (hkaPose*)at;
            if((nint)pose->Skeleton != kept.Skeleton || pose->ModelPose.Length != kept.Count) continue;
            var bones = pose->ModelPose.Data;
            for(var i = 0; i < kept.Count; i++) {
                if(Fine(bones + i, kept.Was[i])) continue;
                wrong ??= $"{(pose->Skeleton != null && i < pose->Skeleton->Bones.Length ? pose->Skeleton->Bones[i].Name.String : "?")} at {*(Vector3*)&bones[i].Translation}, turned {*(Quaternion*)&bones[i].Rotation}, sized {*(Vector3*)&bones[i].Scale}";
                new ReadOnlySpan<hkQsTransformf>(kept.Was, 0, kept.Count).CopyTo(new Span<hkQsTransformf>(bones, kept.Count));
                PutBack++;
                break;
            }
        }
        if(gone != null) foreach(var at in gone) poses.Remove(at);
        if(wrong != null) Last = wrong;
        return wrong;
    }

    private static bool Fine(hkQsTransformf* bone, in hkQsTransformf was) {
        Vector4 at = *(Vector4*)&bone->Translation, turn = *(Vector4*)&bone->Rotation, size = *(Vector4*)&bone->Scale;
        fixed(hkQsTransformf* had = &was) {
            // (as the game had it, whatever that is: not ours)
            Vector4 atWas = *(Vector4*)&had->Translation, sizeWas = *(Vector4*)&had->Scale;
            if(at == atWas && size == sizeWas && turn == *(Vector4*)&had->Rotation) return true;
            var (off, far, long_) = (new Vector3(at.X - atWas.X, at.Y - atWas.Y, at.Z - atWas.Z).LengthSquared(), new Vector3(at.X, at.Y, at.Z).LengthSquared(), turn.LengthSquared());
            // (written so that no number at all isn't fine either)
            return off < Far * Far && far < FarMore * FarMore && long_ > .25f && long_ < 4 && MathF.Abs(size.X) < Big && MathF.Abs(size.Y) < Big && MathF.Abs(size.Z) < Big;
        }
    }

    internal static void Forget() { poses.Clear(); on = false; }
}
