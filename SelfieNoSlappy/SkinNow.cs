using System;
using System.Collections.Generic;
using System.Numerics;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace PhoneSelfie;

/// <summary>Where a skin is right now. Each bone is read once in the bone update and once in the UI per frame: whoever poses a
/// body after that says so (Forget), or what's asked next is still where it was. A point goes with its bones as posed this frame (springs, the hand's
/// bend...), times what Customize+ &amp; co did to each of them after us (measured last frame: the bone as we left it against as it's drawn). That's on
/// the body's own record (Body), there once whoever asks: the static half of this.</summary>
internal sealed unsafe class SkinNow() {

    // ---------------------------------------------------------------- what Customize+ & co do after us

    /// <summary>Bone update (end): the bones as we leave them, to compare with how they're drawn.</summary>
    internal static void RecordPre(nint actor) {
        var pose = Pose(actor, out _);
        if(pose == null) return;
        var model = pose->GetSyncedPoseModelSpace();
        if(model == null) return;
        var body = BodyFor(actor);
        var pre = body.PreTurns.Next(model->Length);
        for(var i = 0; i < pre.Length; i++) {
            if(PovHidden(pose, i)) body.Hidden(i, pre.Length, renderFrame);
            var t = (*model)[i];
            pre[i] = ToMatrix(ToVector(t.Translation), new Quaternion(t.Rotation.X, t.Rotation.Y, t.Rotation.Z, t.Rotation.W), ToVector(t.Scale));
        }
        body.PreRig = Skeletons.Of(pose);
        body.Pre = pre;
        body.PreFrame = renderFrame;
    }

    private const float LocalDeltaEase = 0.25f;   // (each frame's measure of Customize+'s turns: this much of the new one)

    private static Quaternion[] turnsLeft = [], turnsDrawn = [];   // (UpdateDelta's own: each bone's turn as we left it and as drawn)

    /// <summary>UI thread: each bone's change from how we left it to how it's drawn (Customize+ scaling and the like).</summary>
    internal static void UpdateDelta(nint actor) {
        var body = BodyFor(actor);
        var pre = body.Pre;
        var pose = Pose(actor, out _);
        if(pre == null || pose == null || body.PreRig != Skeletons.Of(pose)) { body.Delta = null; return; }
        // (only read, never synced from here: asking the game to sync the bones from the UI put them back as just
        // animated - everything posed on them (a crouch held after a kiss, say) gone for what reads them after: a click
        // on them grabbed where they'd be without it. Not in sync now: last time's measure stands)
        if(pose->ModelInSync == 0) return;
        var model = &pose->ModelPose;
        if(model == null || model->Length != pre.Length) { body.Delta = null; return; }
        // (the bones exactly as drawn: next frame, a bone still just so wasn't posed again by the game)
        var drawnRaw = body.DrawnTurns.Next(model->Length);
        for(var i = 0; i < drawnRaw.Length; i++) drawnRaw[i] = (*model)[i];
        body.Drawn = drawnRaw;
        if(handBodies.TryGetValue(actor, out var handBody)) handBody.Drawn = drawnRaw;
        // (left so some frames ago - the hands off them since: against how they stand now, that'd be their own moving about taken for Customize+'s. What
        // was measured last stays: with every hand off, the preview went further off the body the more its pose changed, till the next slap)
        if(renderFrame - body.PreFrame > 1) return;
        var delta = body.DeltaTurns.Next(pre.Length);
        var posts = body.PostTurns.Next(pre.Length);
        if(turnsLeft.Length < pre.Length) (turnsLeft, turnsDrawn) = (new Quaternion[pre.Length], new Quaternion[pre.Length]);
        for(var i = 0; i < pre.Length; i++) {
            var t = (*model)[i];
            var post = ToMatrix(ToVector(t.Translation), new Quaternion(t.Rotation.X, t.Rotation.Y, t.Rotation.Z, t.Rotation.W), ToVector(t.Scale));
            posts[i] = post;
            (turnsLeft[i], turnsDrawn[i]) = (RigidTurn(pre[i]), RigidTurn(post));
            delta[i] = Matrix4x4.Invert(pre[i], out var undo) ? undo * post : Matrix4x4.Identity;
            if(!float.IsFinite(delta[i].M11) || !float.IsFinite(delta[i].M41)) delta[i] = Matrix4x4.Identity;
        }
        // per bone, against its parent: what Customize+ does to the bone itself (a rotation on the upper arm, say) -
        // the same whatever the pose, unlike the change in model space (which carries everything above it)
        var parents = pose->Skeleton->ParentIndices;
        var local = body.LocalTurns.Next(pre.Length);
        for(var i = 0; i < pre.Length; i++) {
            local[i] = Matrix4x4.Identity;
            int parent = i < parents.Length ? parents[i] : -1;
            if(parent < 0 || parent >= pre.Length) continue;
            // (turns and shifts only: Customize+'s sizes don't carry to a bone's children - unless propagated, and then
            // they show up as moved children - so with sizes left in, a child against a stretched parent comes out skewed)
            // (with turns, not matrices turned round: this goes over every bone of everyone with a hand on someone, each frame)
            var leftBack = Quaternion.Conjugate(turnsLeft[parent]);
            var drawnBack = Quaternion.Conjugate(turnsDrawn[parent]);
            var undo = Quaternion.Conjugate(leftBack * turnsLeft[i]);
            var d = Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(undo * (drawnBack * turnsDrawn[i])));
            d.Translation = Vector3.Transform(Vector3.Transform(posts[i].Translation - posts[parent].Translation, drawnBack) - Vector3.Transform(pre[i].Translation - pre[parent].Translation, leftBack), undo);
            if(float.IsFinite(d.M11) && float.IsFinite(d.M41)) local[i] = d;
        }
        // (eased too: undoing Customize+ by what was measured, and measuring what that gives, went back and forth every
        // frame - each frame's undo set the next frame's measure off the other way. Every posed finger shook a little)
        var oldLocal = body.LocalDelta;
        if(oldLocal != null && oldLocal.Length == local.Length)
            for(var i = 0; i < local.Length; i++) if(!body.WasHidden(i)) local[i] = Matrix4x4.Lerp(oldLocal[i], local[i], LocalDeltaEase);
        body.LocalDelta = local;
        body.Post = posts;
        body.Legs.Drawn(posts);
        // eased a little (it's measured on last frame's pose: no jitter from frame to frame)
        var old = body.Delta;
        if(old != null && old.Length == delta.Length)
            for(var i = 0; i < delta.Length; i++) if(!body.WasHidden(i)) delta[i] = Matrix4x4.Lerp(old[i], delta[i], 0.5f);
        body.Delta = delta;
        body.DeltaFrame = renderFrame;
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
        using var lent1 = Spare.Map(out Dictionary<int, Matrix4x4> wanted);
        foreach(var index in tree) {
            if(index >= local.Length) return false;
            var bone = BoneAt(pose, index, hkaPose.PropagateOrNot.DontPropagate);
            if(bone == null) return false;
            wanted[index] = ToMatrix(ToVector(bone->Translation), new Quaternion(bone->Rotation.X, bone->Rotation.Y, bone->Rotation.Z, bone->Rotation.W), ToVector(bone->Scale));
        }
        if(handRoot >= 0 && wanted.TryGetValue(handRoot, out var hand)) wantedHand = hand;
        // Customize+ works on the bones as we leave them: its turns (and shifts) on a bone, carried down to its children;
        // its sizes on each bone itself. Measured per bone against its parent (turns and shifts only), it's
        //   drawn (against its parent as drawn) = (its change) x (ours against our parent)
        // and we want each bone drawn turned / placed just as posed against its posed parent - so it's set to
        //   (its change undone) x (as posed) x (posed parent undone) x (parent as we set it)
        // with its size left as posed (Customize+ then puts its own sizes on top: they stay)
        // (fingers: their own turns from Customize+ left be, unless asked - they're carried with the hand either way.
        // Holding a leash / a phone, the hand needs to be where it's posed - the fingers don't, and undoing it there
        // shook them)
        using var lent2 = Spare.Set(out HashSet<int> fingerBones);
        if(!fingers && handRoot >= 0) foreach(var index in Subtree(body, pose, handRoot)) if(index != handRoot) fingerBones.Add(index);
        using var lent3 = Spare.Map(out Dictionary<int, Matrix4x4> written);
        using var lent4 = Spare.List(out List<(int Index, Vector3 At, Quaternion Turn, Vector3 Scale)> sets);
        foreach(var index in tree) {
            int parent = parents[index];
            Matrix4x4 parentWanted, parentSet;
            if(wanted.TryGetValue(parent, out var pw)) { parentWanted = Rigid(pw); parentSet = written[parent]; }
            else {
                var p = BoneAt(pose, parent, hkaPose.PropagateOrNot.DontPropagate);
                if(p == null) return false;
                parentSet = parentWanted = ToMatrix(ToVector(p->Translation), Quaternion.Normalize(new Quaternion(p->Rotation.X, p->Rotation.Y, p->Rotation.Z, p->Rotation.W)), Vector3.One);
            }
            var own = fingerBones.Contains(index) ? Matrix4x4.Identity : local[index];
            if(share < .999f) own = ToMatrix(own.Translation * share, Quaternion.Normalize(Quaternion.Slerp(Quaternion.Identity, RigidTurn(own), share)), Vector3.One);
            if(!Matrix4x4.Invert(own, out var undo) || !Matrix4x4.Invert(parentWanted, out var parentUndo)) return false;
            var set = undo * Rigid(wanted[index]) * parentUndo * parentSet;
            var turn = RigidTurn(set);
            var at = set.Translation;
            if(!float.IsFinite(at.X) || !float.IsFinite(turn.W)) return false;
            written[index] = ToMatrix(at, turn, Vector3.One);
            var w = wanted[index];
            var size = new Vector3(new Vector3(w.M11, w.M12, w.M13).Length(), new Vector3(w.M21, w.M22, w.M23).Length(), new Vector3(w.M31, w.M32, w.M33).Length());
            sets.Add((index, at, turn, size));
        }
        foreach(var (index, at, turn, scale) in sets) {
            var target = BoneAt(pose, index, hkaPose.PropagateOrNot.DontPropagate);
            if(target == null) continue;
            target->Translation.X = at.X; target->Translation.Y = at.Y; target->Translation.Z = at.Z;
            target->Rotation.X = turn.X; target->Rotation.Y = turn.Y; target->Rotation.Z = turn.Z; target->Rotation.W = turn.W;
            target->Scale.X = scale.X; target->Scale.Y = scale.Y; target->Scale.Z = scale.Z;
        }
        return true;
    }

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
