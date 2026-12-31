using Ape.Posing;
using System;
using System.Collections.Generic;
using System.Numerics;
using FFXIVClientStructs.Havok.Animation.Rig;

namespace GrabbySlappy;

// Hands on a body a phone has turned. The hands are posed before the phones - so a hand on your own hips, chest or head
// was put where they'd be without the turn, and whoever held you had their hand there too. Those are put off till the
// body's turned (as the kiss does with hands held), and what's picked with the mouse goes by the body as it's drawn.
internal sealed partial class PhoneBodies(Scene scene, Crouching crouching, Func<nint, bool> kissed) {
    private readonly System.Collections.Concurrent.ConcurrentDictionary<nint, int> phoneTurnedAt = ByAddress.Shared<int>();   // (who a phone turned, and the frame it last did)
    internal void NotePhoneTurn(nint who) => phoneTurnedAt[who] = renderFrame;
    internal bool PhoneTurned(nint actor, bool thisFrame = false) =>
        phoneTurnedAt.TryGetValue(actor, out var at) && (thisFrame ? at == renderFrame : at >= renderFrame - 2);

    /// <summary>...and how they're drawn is measured each frame (a crowd's aren't - what was last measured of them could be old).</summary>
    internal bool PhoneDrawn(nint actor) => PhoneTurned(actor) && Follows(actor);

    internal void RefreshTurns(SkinNow skinNow) {
        foreach(var (actor, at) in phoneTurnedAt) {
            if(at < renderFrame - 2) phoneTurnedAt.TryRemove(actor, out _);
            else skinNow.Forget(actor);   // (read before the turn: read again)
        }
    }
}

internal sealed partial class PhonePoser {
    /// <summary>A hand closed tight round the stick: the fist round a handle, the fingers curled on in further (it's much thinner than what that grip was made for).</summary>
    private unsafe void StickFist(Body body, hkaPose* pose, int side, BoneSet touched) {
        handPoser.GripFingersPose(body, pose, side, touched, 0);
        if(!handPoser.HandFrame(body, pose, side, out var f, out var n, out _) || FingersOf(body, pose, side) is not { } hand) return;
        var across = SafeNormal(Vector3.Cross(f, n), Vector3.UnitX);   // (turning the fingers toward the palm)
        Span<ReachMove> moves = stackalloc ReachMove[2];
        for(var finger = HandFinger.Thumb; finger <= HandFinger.Little; finger++) {
            var thumb = finger == HandFinger.Thumb;
            var curl = (thumb ? config.LeashThumbCurl : config.LeashGripCurl) * MathF.PI / 180;
            int first = hand.Bone((finger, 0)), second = hand.Bone((finger, 1)), last = hand.Bone((finger, 2));
            if(MathF.Abs(curl) < 0.001f || first < 0 || second < 0) continue;
            // (the thumb: each joint about its own crosswise axis, on toward the palm side, the second once the first has turned it)
            Vector3 Across(int joint, int next, Quaternion turned) {
                if(!thumb) return across;
                var along = next >= 0 ? Vector3.Transform(SafeNormal(hand.Now[next].Position - hand.Now[joint].Position, f), turned) : f;
                return Vector3.Transform(SafeNormal(Vector3.Cross(along, n), Vector3.UnitX), Quaternion.Inverse(turned));
            }
            var own = Across(first, second, Quaternion.Identity);
            var (a, b) = thumb ? (.45f, .55f) : (.4f, .6f);
            FingerBones.Put(body, pose, moves[..HandShapes.CurlMoves([new(first, own, -MathF.PI, MathF.PI, a),
                new(second, Across(second, last, Quaternion.CreateFromAxisAngle(own, curl * a)), -MathF.PI, MathF.PI, b)], curl, moves, openingShare: 1)], touched);
        }
    }

    /// <summary>(After the phones) whoever's been turned to theirs: read again.</summary>
    internal void HandsAfterPhones() => phoneBodies.RefreshTurns(skinNow);
}

internal sealed partial class PhoneBodies {
    /// <summary>(Off the bone update) how far one of their other skeletons - the hair's, the face's, a tail's - is from
    /// where the body as drawn has the bone it hangs on. Nothing if it's there already.</summary>
    internal unsafe Matrix4x4 PhoneHungShift(nint actor, hkaPose* hung) {
        if(OnBoneThread || hung == null || hung->Skeleton == null || !PhoneDrawn(actor) || BodyFor(actor).Drawn is not { } drawn) return Matrix4x4.Identity;
        if(crouching.Shifts(actor)) return Matrix4x4.Identity;   // (crouched: moved by that)
        // Presence knows the actor. Each of their poses has its own shift for this frame.
        if(!phoneHung.TryGetValue(actor, out var had)) {
            ByAddress.MakeRoom(phoneHung, 64, actor);
            had = (renderFrame, new());
        } else if(had.Frame != renderFrame) had.Shifts.Clear();
        else if(had.Shifts.TryGetValue((nint)hung, out var known)) return known;
        phoneHung[actor] = (renderFrame, had.Shifts);
        return had.Shifts[(nint)hung] = PhoneHungFrom(actor, hung, drawn);
    }
    private readonly Dictionary<nint, (int Frame, Dictionary<nint, Matrix4x4> Shifts)> phoneHung = ByAddress.Map<(int, Dictionary<nint, Matrix4x4>)>();   // (UI only)

    private unsafe Matrix4x4 PhoneHungFrom(nint actor, hkaPose* hung, FFXIVClientStructs.Havok.Common.Base.Math.QsTransform.hkQsTransformf[] drawn) {
        var body = HandBody(actor);
        var pose = Pose(actor, out _);
        if(pose == null || pose == hung) return Matrix4x4.Identity;
        var bones = hung->Skeleton->Bones;
        for(var i = 0; i < bones.Length; i++) {
            var text = BoneText(hung, i);
            var name = BoneName.Is(text, "j_kao") ? "j_kao" : BoneName.Is(text, "j_kosi") ? "j_kosi" : null;
            if(name == null) continue;
            var on = BoneIndex(body, pose, name);
            if(on < 0 || on >= drawn.Length || !PeekModel(hung, i, out var now)) break;
            return SkinMoves.Between(now, drawn[on]);
        }
        return Matrix4x4.Identity;
    }
}
