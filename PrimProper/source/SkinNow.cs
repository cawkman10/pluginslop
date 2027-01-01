using System.Runtime.InteropServices;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace GrabbySlappy;

/// <summary>Where the skin and loose parts sit on a body that moves after the hands.</summary>
internal sealed class SkinMoves {
    /// <summary>What takes a bone of another of their skeletons (the hair's, the face's, a tail's) to where the body as drawn has the one it hangs on.</summary>
    internal unsafe delegate Matrix4x4 HungShift(nint actor, hkaPose* hung);
    /// <summary>A crouch has moved them just now, and what it did to that bone of another of their skeletons.</summary>
    internal required Func<nint, bool> Crouched { get; init; }
    internal required Func<nint, string, Matrix4x4> CrouchedHung { get; init; }
    /// <summary>A phone has turned them, and how they're drawn is measured.</summary>
    internal required Func<nint, bool> PhoneDrawn { get; init; }
    internal required HungShift PhoneHung { get; init; }

    /// <summary>The preview runs before a mouth lowers the body. Follow the same head or hips as the skin,
    /// even for a lock on the main skeleton. Once the mouth has finished, the live bones are already there.</summary>
    internal unsafe Matrix4x4 Shown(nint actor, hkaPose* part, string bone) {
        if(bodies.TryGetValue(actor, out var body) && !body.AsPosed && body.KissPosedFrame >= renderFrame - 2 && body.Drawn is { } drawn) {
            var pose = Pose(actor, out _);
            if(pose != null && drawn.Length == pose->ModelPose.Length && (body.PreRig == null || body.PreRig == Skeletons.Of(pose)) &&
                DrawnShift(pose, part, drawn, bone) is { } shift) return shift;
        }
        if(OnBoneThread) return Matrix4x4.Identity;
        return Crouched(actor) ? CrouchedHung(actor, bone) : PhoneHung(actor, part);
    }

    /// <summary>Measure from the attachment's own copy of the joint so an already lowered head stays put.</summary>
    internal static unsafe Matrix4x4? DrawnShift(PoseView pose, hkaPose* part, hkQsTransformf[] drawn, string bone) {
        var joint = bone.Contains("sippo", StringComparison.Ordinal) ? "j_kosi" : "j_kao";
        if(!Skeletons.Of(pose).Names.TryGetValue(joint, out var on) || (uint)on >= drawn.Length) return null;
        hkQsTransformf from;
        if(part->Skeleton != null && Skeletons.Of(part).Names.TryGetValue(joint, out var shared)) {
            if(!PeekModel(part, shared, out from)) return null;
        } else if(!PeekModel(pose, on, out from)) return null;
        return Between(from, drawn[on]);
    }

    internal static Matrix4x4 Between(in hkQsTransformf from, in hkQsTransformf to) {
        var turn = Quaternion.Normalize(TurnOf(to) * Quaternion.Conjugate(TurnOf(from)));
        var shift = Matrix4x4.CreateTranslation(-ToVector(from.Translation)) * Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation(ToVector(to.Translation));
        return float.IsFinite(shift.M11 + shift.M41 + shift.M42 + shift.M43) ? shift : Matrix4x4.Identity;
    }
}

/// <summary>Where a skin is right now. Each bone is read once in the bone update and once in the UI per frame: whoever poses a
/// body after that says so (Forget), or what's asked next is still where it was. A point goes with its bones as posed this frame (springs, the hand's
/// bend...), times what Customize+ &amp; co did to each of them after us (measured last frame: the bone as we left it against as it's drawn). That's on
/// the body's own record (Body), there once whoever asks: the static half of this.</summary>
internal sealed unsafe class SkinNow(SkinMoves moves) {
    private const int SkinsKept = 4;   // (somebody's at once: the one they have, and those a hold is still on since they changed)

    private sealed class Kept(List<string> bones) {
        public readonly List<string> Bones = bones;   // (the skin's own list: that's how it's known. Not the skin itself, that would keep it)
        public readonly int[] Frame = Forgotten(bones.Count);
        public readonly Matrix4x4[] Now = new Matrix4x4[bones.Count];   // (each bone's rest-to-now transform)
        public readonly bool[] Found = new bool[bones.Count];
        private static int[] Forgotten(int count) { var all = new int[count]; Array.Fill(all, -1); return all; }
    }

    private readonly Dictionary<nint, List<Kept>> kept = ByAddress.Map<List<Kept>>();
    private (nint Actor, Kept Of)? last;   // (asked for thousands of points in a row)

    internal void Prepare(nint actor, SkinCloud cloud) => Array.Fill(Of(actor, cloud).Frame, -1);

    /// <summary>What's known of that skin on them.</summary>
    private Kept Of(nint actor, SkinCloud cloud) {
        if(last is { } had && had.Actor == actor && had.Of.Bones == cloud.BoneNames) return had.Of;
        if(!kept.TryGetValue(actor, out var theirs)) kept[actor] = theirs = new();
        Kept? its = null;
        foreach(var one in theirs) if(one.Bones == cloud.BoneNames) its = one;   // (no Find: what it's told would be made anew for every point asked for)
        if(its == null) {
            if(theirs.Count == SkinsKept) theirs.RemoveAt(0);
            theirs.Add(its = new(cloud.BoneNames));
        }
        last = (actor, its);
        return its;
    }

    /// <summary>They've been posed since: read again when next asked for.</summary>
    internal void Forget(nint actor) {
        last = null;
        if(kept.TryGetValue(actor, out var theirs)) foreach(var one in theirs) Array.Fill(one.Frame, -1);
    }

    /// <summary>Their skin's been let go of: nothing's kept of it.</summary>
    internal void Drop(nint actor) {
        last = null;
        kept.Remove(actor);
    }

    // ---------------------------------------------------------------- skin points right now (bone update)

    // The UI can see the game's standing pose again after the bone update posed the hands.
    private static int ReadFrame => OnBoneThread ? renderFrame : renderFrame ^ int.MinValue;

    /// <summary>A skin bone's rest-to-drawn-now transform (cached per frame).</summary>
    internal bool SkinBoneNow(Body body, PoseView pose, SkinCloud cloud, int slot, out Matrix4x4 m) {
        m = Matrix4x4.Identity;
        var kept = Of(body.Actor, cloud);
        var frame = ReadFrame;
        if(kept.Frame[slot] == frame) { m = kept.Now[slot]; return kept.Found[slot]; }
        kept.Frame[slot] = frame;
        kept.Found[slot] = false;
        var index = BoneIndex(body, pose, cloud.BoneNames[slot]);
        var inBody = index >= 0;
        // (not in the body's skeleton: the ears' / tail's, in the others)
        hkaPose* hung = null;
        if(!inBody && (!CachedAnyBone(body.Actor, cloud.BoneNames[slot], out hung, out index) || hung == null)) return false;
        PoseView bonePose = inBody ? pose : hung;
        // (only read when in sync - this is asked from the UI too, see Read)
        hkQsTransformf boneNow;
        // (posed by a kiss - crouched to reach, or a stance held after it: that's done after the hands in the frame, so
        // the bones now are still without it - a grab on them went where they'd be standing. Taken as drawn last frame)
        var drawn = body.Drawn;
        if(inBody && !body.AsPosed && (body.KissPosedFrame >= renderFrame - 2 || !OnBoneThread && moves.PhoneDrawn(body.Actor)) && drawn != null && index < drawn.Length) {
            boneNow = drawn[index];
            var was = ToMatrix(ToVector(boneNow.Translation), new Quaternion(boneNow.Rotation.X, boneNow.Rotation.Y, boneNow.Rotation.Z, boneNow.Rotation.W), ToVector(boneNow.Scale));
            m = cloud.RestUndo[slot] * was;
            kept.Now[slot] = m;
            kept.Found[slot] = true;
            return true;
        }
        if(bonePose.ModelInSync == 0 || !PeekModel(bonePose, index, out boneNow)) {
            var bone = BoneAt(bonePose, index, hkaPose.PropagateOrNot.DontPropagate);
            if(bone == null) return false;
            boneNow = *bone;
        }
        boneNow = PovUnhidden(bonePose, index, boneNow);
        var now = ToMatrix(ToVector(boneNow.Translation), new Quaternion(boneNow.Rotation.X, boneNow.Rotation.Y, boneNow.Rotation.Z, boneNow.Rotation.W), ToVector(boneNow.Scale));
        // (your head hidden in first person: as posed - what's measured of it as drawn is down in the neck)
        m = cloud.RestUndo[slot] * DrawnBone.Now(now, PovHidden(bonePose, index), null, inBody ? DeltaOf(body, index) : null);
        if(!inBody) m *= moves.Shown(body.Actor, hung, cloud.BoneNames[slot]);
        kept.Now[slot] = m;
        kept.Found[slot] = true;
        return true;
    }

    /// <summary>Where a skin point is drawn right now, and its facing (its character's model space).</summary>
    internal bool SkinPointNow(Body body, PoseView pose, SkinCloud cloud, SkinVertex v, out Vector3 at, out Vector3 normal) {
        at = default; normal = default;
        var sum = Vector3.Zero;
        var facing = Vector3.Zero;
        var total = 0f;
        var kept = Of(body.Actor, cloud);
        var frame = ReadFrame;
        for(var k = 0; k < v.Bones.Length; k++) {
            var slot = v.Bones[k];
            Matrix4x4 m;
            if(kept.Frame[slot] == frame) {
                if(!kept.Found[slot]) continue;
                m = kept.Now[slot];
            } else if(!SkinBoneNow(body, pose, cloud, slot, out m)) continue;
            sum += Vector3.Transform(v.Rest, m) * v.Weights[k];
            facing += Vector3.TransformNormal(v.RestNormal, m) * v.Weights[k];
            total += v.Weights[k];
        }
        // (no number: some hair mods have such points. Nearest to anything, as no comparison holds for them - and the arm went with it)
        if(!(total >= 0.01f) || !float.IsFinite(sum.LengthSquared() + facing.LengthSquared())) return false;
        at = sum / total;
        normal = facing.LengthSquared() > 1e-10f ? Vector3.Normalize(facing) : Vector3.Zero;
        return true;
    }

    // ---------------------------------------------------------------- what Customize+ & co do after us

    /// <summary>Bone update (end): the bones as we leave them, to compare with how they're drawn. Asked for by each that posed them, up to five
    /// times a frame: only copied here, and worked on once they've been drawn.</summary>
    internal static void RecordPre(nint actor) {
        var pose = Pose(actor, out _);
        if(pose == null) return;
        var model = pose->GetSyncedPoseModelSpace();
        if(model == null) return;
        var body = BodyFor(actor);
        var now = new ReadOnlySpan<hkQsTransformf>(model->Data, model->Length);
        // (once more in the same frame: over the last one)
        var pre = body.PreFrame == renderFrame && body.Pre is { } had && had.Length == now.Length ? had : body.PreTurns.Next(now.Length);
        now.CopyTo(pre);
        PovHiddenBones(pose, body, pre.Length);
        body.PreRig = Skeletons.Of(pose);
        body.Pre = pre;
        body.PreFrame = renderFrame;
        MeasuredRecorded(actor);
    }

    private const float LocalDeltaEase = 0.25f;   // (each frame's measure of Customize+'s turns: this much of the new one)
    private const int CalmAfter = 60;             // (frames in a row nobody changed anything: what's eased out of is down to a millionth)

    private static readonly Dictionary<int, Matrix4x4[]> none = new();   // (nothing changed, by how many bones: never written to)
    private static Matrix4x4[] None(int length) {
        if(none.TryGetValue(length, out var had)) return had;
        if(none.Count >= 32) none.Clear();
        Array.Fill(had = new Matrix4x4[length], Matrix4x4.Identity);
        return none[length] = had;
    }
    private static void PovHiddenBones(hkaPose* pose, Body body, int bones) {
        if(!OnBoneThread || !HiddenHead.Any) return;
        for(var i = 0; i < bones; i++) if(PovHidden(pose, i)) body.Hidden(i, bones, renderFrame);
    }

    private static Matrix4x4 Whole(in hkQsTransformf t) => ToMatrix(ToVector(t.Translation), TurnOf(t), ToVector(t.Scale));
    /// <summary>Its turn, off a bone with a size of its own too: turned over by none.</summary>
    private static Quaternion Straight(in hkQsTransformf t) =>
        t.Scale.X > 0 && t.Scale.Y > 0 && t.Scale.Z > 0 && TurnOf(t) is var turn && turn.LengthSquared() > 1e-8f ? Quaternion.Normalize(turn) : RigidTurn(Whole(t));

    /// <summary>UI thread: each bone's change from how we left it to how it's drawn (Customize+ scaling and the like).</summary>
    internal static void UpdateDelta(nint actor) {
        var body = BodyFor(actor);
        var pre = body.Pre;
        var pose = Pose(actor, out _);
        if(pre == null || pose == null || body.PreRig != Skeletons.Of(pose)) { (body.Delta, body.Calm) = (null, 0); return; }
        // (only read, never synced from here: asking the game to sync the bones from the UI put them back as just
        // animated - everything posed on them (a crouch held after a kiss, say) gone for what reads them after: a click
        // on them grabbed where they'd be without it. Not in sync now: last time's measure stands)
        if(pose->ModelInSync == 0) return;
        if(pose->ModelPose.Length != pre.Length) { (body.Delta, body.Calm) = (null, 0); return; }
        // (the bones exactly as drawn: next frame, a bone still just so wasn't posed again by the game)
        var drawn = body.DrawnTurns.Next(pre.Length);
        new ReadOnlySpan<hkQsTransformf>(pose->ModelPose.Data, pre.Length).CopyTo(drawn);
        body.Drawn = drawn;
        if(handBodies.TryGetValue(actor, out var handBody)) handBody.Drawn = drawn;
        // (left so some frames ago - the hands off them since: against how they stand now, that'd be their own moving about taken for Customize+'s. What
        // was measured last stays: with every hand off, the preview went further off the body the more its pose changed, till the next slap)
        if(renderFrame - body.PreFrame > 1) return;
        body.Legs.Drawn(drawn);
        // Nobody did anything to them after us - no Customize+ on them, or it has nothing for these bones: as we left them to the bit, and there's nothing to measure.
        if(MemoryMarshal.AsBytes(drawn.AsSpan()).SequenceEqual(MemoryMarshal.AsBytes(pre.AsSpan()))) {
            if(body.Delta == null || body.Delta.Length != pre.Length || body.Calm > 0 && body.Calm >= CalmAfter) {
                body.Delta = body.LocalDelta = None(pre.Length);
                (body.Calm, body.DeltaFrame) = (CalmAfter, renderFrame);
                return;
            }
            body.Calm++;
        } else body.Calm = 0;
        var oldDelta = body.Delta is { } d0 && d0.Length == pre.Length ? d0 : null;
        var oldLocal = body.LocalDelta is { } l0 && l0.Length == pre.Length ? l0 : null;
        var delta = body.DeltaTurns.Next(pre.Length);
        var local = body.LocalTurns.Next(pre.Length);
        var parents = pose->Skeleton->ParentIndices;
        Span<bool> changed = pre.Length <= 1024 ? stackalloc bool[pre.Length] : new bool[pre.Length];
        for(var i = 0; i < pre.Length; i++) changed[i] = !Same(pre[i], drawn[i]);
        for(var i = 0; i < pre.Length; i++) {
            var (its, own) = (Matrix4x4.Identity, Matrix4x4.Identity);
            int parent = i < parents.Length ? parents[i] : -1;
            if(changed[i]) {
                if(Matrix4x4.Invert(Whole(pre[i]), out var undone)) its = undone * Whole(drawn[i]);
                if(!float.IsFinite(its.M11) || !float.IsFinite(its.M41)) its = Matrix4x4.Identity;
            }
            // per bone, against its parent: what Customize+ does to the bone itself (a rotation on the upper arm, say) -
            // the same whatever the pose, unlike the change in model space (which carries everything above it)
            if((uint)parent < (uint)pre.Length && (changed[i] || changed[parent])) {
                // (turns and shifts only: Customize+'s sizes don't carry to a bone's children - unless propagated, and then
                // they show up as moved children - so with sizes left in, a child against a stretched parent comes out skewed)
                var leftBack = Quaternion.Conjugate(Straight(pre[parent]));
                var drawnBack = Quaternion.Conjugate(Straight(drawn[parent]));
                var undo = Quaternion.Conjugate(leftBack * Straight(pre[i]));
                var d = Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(undo * (drawnBack * Straight(drawn[i]))));
                d.Translation = Vector3.Transform(Vector3.Transform(ToVector(drawn[i].Translation) - ToVector(drawn[parent].Translation), drawnBack) - Vector3.Transform(ToVector(pre[i].Translation) - ToVector(pre[parent].Translation), leftBack), undo);
                if(float.IsFinite(d.M11) && float.IsFinite(d.M41)) own = d;
            }
            // (eased: undoing Customize+ by what was measured, and measuring what that gives, went back and forth every frame - each frame's undo set
            // the next frame's measure off the other way, and every posed finger shook a little. The other a little too: it's measured on last frame's pose)
            var eased = !body.WasHidden(i);
            delta[i] = oldDelta == null || !eased || its.IsIdentity && oldDelta[i].IsIdentity ? its : Eased(oldDelta[i], its, 0.5f);
            local[i] = oldLocal == null || !eased || own.IsIdentity && oldLocal[i].IsIdentity ? own : Eased(oldLocal[i], own, LocalDeltaEase);
        }
        (body.Delta, body.LocalDelta, body.DeltaFrame) = (delta, local, renderFrame);
    }

    /// <summary>On its way there - and there, once it's nearer than can be told. (Ever a little less away from it, each number ended up among those
    /// a processor takes a hundred times as long for, and stayed there: every bone of everyone, every frame)</summary>
    private static Matrix4x4 Eased(in Matrix4x4 was, in Matrix4x4 now, float share) {
        ref readonly var a = ref Unsafe.As<Matrix4x4, Vector512<float>>(ref Unsafe.AsRef(in was));
        ref readonly var b = ref Unsafe.As<Matrix4x4, Vector512<float>>(ref Unsafe.AsRef(in now));
        return Vector512.LessThanOrEqualAll(Vector512.Abs(a - b), Vector512.Create(1e-7f)) ? now : Matrix4x4.Lerp(was, now, share);
    }

    /// <summary>Cancels Customize+'s turns on an arm (each bone's own, carried down the chain) - only its turns: its
    /// sizes and shifts stay (a bigger arm / hand stays bigger, as in your profile). Each bone under
    /// <paramref name="root"/> is set so that, once Customize+ is applied on top, it's drawn turned just as posed.
    /// The hand as wanted (before this) comes back in <paramref name="wantedHand"/>, to measure where it's drawn.
    /// <paramref name="share"/>: how much of them - an arm only part of the way into a pose still has the rest of them on it,
    /// or it'd jump by them as it's taken up and let go of. False if Customize+'s changes aren't measured yet.</summary>
    internal static bool CancelAfterUs(Body record, Body body, hkaPose* pose, int root, int handRoot, out Matrix4x4 wantedHand, bool fingers = true, float share = 1) {
        wantedHand = Matrix4x4.Identity;
        var local = record.LocalDelta;
        if(local == null || root < 0 || share <= .001f) return false;
        var parents = pose->Skeleton->ParentIndices;
        var tree = Subtree(body, pose, root);
        if(handRoot >= 0 && Array.IndexOf(tree, handRoot) >= 0) {
            var hand = BoneAt(pose, handRoot, hkaPose.PropagateOrNot.DontPropagate);
            if(hand == null) return false;
            wantedHand = Whole(*hand);
        }
        // (nothing of Customize+'s on any of them: they're drawn as posed)
        var any = false;
        foreach(var index in tree) {
            if(index >= local.Length) return false;
            any |= !local[index].IsIdentity;
        }
        if(!any) return true;
        // Customize+ works on the bones as we leave them: its turns (and shifts) on a bone, carried down to its children;
        // its sizes on each bone itself. Measured per bone against its parent (turns and shifts only), it's
        //   drawn (against its parent as drawn) = (its change) x (ours against our parent)
        // and we want each bone drawn turned / placed just as posed against its posed parent - so it's set to
        //   (its change undone) x (as posed) x (posed parent undone) x (parent as we set it)
        // with its size left as posed (Customize+ then puts its own sizes on top: they stay)
        // (fingers: their own turns from Customize+ left be, unless asked - they're carried with the hand either way.
        // Holding a leash / a phone, the hand needs to be where it's posed - the fingers don't, and undoing it there
        // shook them)
        var fingerBones = !fingers && handRoot >= 0 ? Subtree(body, pose, handRoot) : [];
        // (by its place in the skeleton: as posed, and as it's set. Turns and places, a turn undone is its other way round: no matrices)
        var count = parents.Length;
        if(cancelPosedHere is not { } cancelPosed || cancelPosed.Length < count) cancelPosedHere = cancelPosed = new (Vector3, Quaternion)[count];
        if(cancelSetHere is not { } cancelSet || cancelSet.Length < count) cancelSetHere = cancelSet = new (Vector3, Quaternion)[count];
        using var lent = Spare.Bones(out BoneSet done);
        using var lentFingers = Spare.Bones(out BoneSet spared);
        spared.Add(fingerBones);
        foreach(var index in tree) {
            int parent = parents[index];
            var bone = BoneAt(pose, index, hkaPose.PropagateOrNot.DontPropagate);
            if(bone == null) return false;
            var posed = cancelPosed[index] = (ToVector(bone->Translation), Straight(*bone));
            if(!done.Contains(parent)) {
                var p = parent < 0 ? null : BoneAt(pose, parent, hkaPose.PropagateOrNot.DontPropagate);
                if(p == null) return false;
                cancelPosed[parent] = cancelSet[parent] = (ToVector(p->Translation), Quaternion.Normalize(TurnOf(*p)));
                done.Add(parent);
            }
            var (parentAt, parentTurn) = cancelPosed[parent];
            var (setAt, setTurn) = cancelSet[parent];
            var (ownAt, ownTurn) = (index != handRoot && spared.Contains(index)) || local[index].IsIdentity ? (Vector3.Zero, Quaternion.Identity) : (local[index].Translation, RigidTurn(local[index]));
            if(share < .999f) (ownAt, ownTurn) = (ownAt * share, Quaternion.Normalize(Quaternion.Slerp(Quaternion.Identity, ownTurn, share)));
            var parentBack = Quaternion.Conjugate(parentTurn);
            // (as posed, against its posed parent; its change taken off it first)
            var (relAt, relTurn) = (Vector3.Transform(posed.At - parentAt, parentBack), parentBack * posed.Turn);
            var undo = Quaternion.Conjugate(ownTurn);
            var at = Vector3.Transform(-ownAt, undo);
            var turn = Quaternion.Normalize(setTurn * relTurn * undo);
            at = setAt + Vector3.Transform(relAt + Vector3.Transform(at, relTurn), setTurn);
            if(!float.IsFinite(at.X) || !float.IsFinite(turn.W)) return false;
            cancelSet[index] = (at, turn);
            done.Add(index);
        }
        foreach(var index in tree) {
            var target = BoneAt(pose, index, hkaPose.PropagateOrNot.DontPropagate);
            if(target == null) continue;
            var (at, turn) = cancelSet[index];
            *(Vector3*)&target->Translation = at;
            *(Quaternion*)&target->Rotation = turn;
        }
        return true;
    }
    [ThreadStatic] private static (Vector3 At, Quaternion Turn)[]? cancelPosedHere, cancelSetHere;

    /// <summary>A bone's turn and place only (its size taken out).</summary>
    internal static Matrix4x4 Rigid(Matrix4x4 m) => ToMatrix(m.Translation, RigidTurn(m), Vector3.One);

    internal static Quaternion RigidTurn(Matrix4x4 m) {
        var x = SafeNormal(new Vector3(m.M11, m.M12, m.M13), Vector3.UnitX);
        var y = SafeNormal(new Vector3(m.M21, m.M22, m.M23), Vector3.UnitY);
        var z = SafeNormal(new Vector3(m.M31, m.M32, m.M33), Vector3.UnitZ);
        var r = new Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1);
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(r));
    }
}
