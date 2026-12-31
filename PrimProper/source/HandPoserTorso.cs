using System;
using System.Collections.Generic;
using System.Numerics;
using Ape.Posing;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace GrabbySlappy;

// The upper body turned and bent after what the hands hold, the head kept where it looked.
internal sealed unsafe partial class HandPoser {
    /// <summary>Is the upper body free to go with a hand: stood on their own, no one's hands, phone, kiss or DPS on it.</summary>
    internal unsafe bool UpperBodyFree(nint actor, Body body, PoseView pose, int side) {
        var mine = SelfActor()?.Address == actor;
        var remote = mine ? null : pairs.For(actor);
        if(!(mine ? config.GrabTwist : remote?.Grabs.GrabTwist ?? true) || !phoneBodies.PhoneHipsFree(actor)) return false;
        if((mine ? fighting() || phone.IsOut : remote?.Fight.In == true || remote?.Phone.PhoneUp == true) || phoneBodies.InPhonePose(actor)) return false;
        var back = BoneIndex(body, pose, TwistJoints[0]);
        if(back < 0 || scene.Posed.Has(actor, back) || Lowered(actor, back)) return false;
        var other = SideName[1 - side];
        return !scene.Posed.Has(actor, BoneIndex(body, pose, $"j_te_{other}")) && !scene.Posed.Has(actor, BoneIndex(body, pose, $"j_ude_b_{other}"));
    }

    /// <summary>The upper body's bones as the game has them this frame, noted as an arm's are - it's about to be turned.</summary>
    internal unsafe void StartUpperBody(nint actor, Body body, PoseView pose, BoneMap<hkQsTransformf> starts) {
        var back = BoneIndex(body, pose, TwistJoints[0]);
        if(back < 0) return;
        foreach(var index in Subtree(body, pose, back)) {
            if(starts.ContainsKey(index)) continue;
            var bone = BoneAt(pose, index, hkaPose.PropagateOrNot.DontPropagate);
            if(bone == null) continue;
            var start = handFrame.StartAfterHands(body, actor, index, *bone);
            *bone = start;
            starts[index] = start;
        }
    }

    /// <summary>The upper body turned to help a hand get there - the head left facing as it was. Returns the chest's turn (model
    /// space).</summary>
    internal unsafe Quaternion TurnUpperBody(nint actor, Body body, PoseView pose, Quaternion heading, Vector3 by, float outward, BoneMap<hkQsTransformf> starts, BoneSet touched) {
        if(!float.IsFinite(by.LengthSquared()) || by.LengthSquared() < 1e-6f || !Read(pose, BoneIndex(body, pose, "j_kao"), out _, out var headWas)) return Quaternion.Identity;
        Span<ReachMove> moves = stackalloc ReachMove[3];
        moves = moves[..BodyReach.TurnBack(StanceReach.Back(body, pose, ref backModel), heading, new(-outward * by.X, by.Y, -outward * by.Z), TwistShare, moves)];
        var all = Quaternion.Identity;
        foreach(ref readonly var move in moves) {
            PutMove(body, pose, move, touched);
            all = Quaternion.Normalize(move.Rotation * all);
        }
        MoveHungSkeletons(actor, pose.Live, starts);
        KeepHeadOnTarget(actor, body, pose, headWas, 1f, touched);
        return all;
    }

    private MotionTransform[] backModel = [];
    private readonly Dictionary<nint, Dictionary<int, (hkQsTransformf Base, hkQsTransformf Result)>> twistWritten = ByAddress.Map<Dictionary<int, (hkQsTransformf Base, hkQsTransformf Result)>>();
    internal static readonly float[] TwistShare = { 0.3f, 0.35f, 0.35f };

    /// <summary>The body turned, leant, bent or crouched to a reach carries the head with it - off the one the game has it
    /// looking at. Given back by the neck and the head (half each, at most 80°): the head as the game had it, on them.</summary>
    private unsafe void KeepHeadOnTarget(nint actor, Body body, PoseView pose, Quaternion was, float weight, BoneSet touched) {
        var neck = BoneIndex(body, pose, "j_kubi");
        var head = BoneIndex(body, pose, "j_kao");
        if(neck < 0 || head < 0 || !Read(pose, head, out var headAt, out var now) || !Read(pose, neck, out var neckAt, out var neckNow)) return;
        if(LoggingOn && renderFrame % 60 == 0 && (Moment.You?.Address == actor || SelfActor()?.Address == actor))
            Log.Trace("hands", $"head kept on the target: the reach took it {2 * MathF.Acos(Math.Clamp(MathF.Abs(Quaternion.Dot(was, now)), 0f, 1f)) * 180 / MathF.PI:0}° off, given back {Math.Clamp(weight, 0f, 1f) * 100:0}%");
        var kept = HeadSolver.Keep(new(neckAt, headAt, default, Quaternion.Identity, neckNow, now, Quaternion.Identity, Quaternion.Identity), was, weight, 80f * MathF.PI / 180f);
        if(!kept.Found || kept.NeckDelta == Quaternion.Identity && kept.HeadDelta == Quaternion.Identity) return;
        var tree = Subtree(body, pose, neck);
        using var lent4 = Spare.Bones(out BoneMap<hkQsTransformf> bases);
        foreach(var index in tree) {
            var bone = BoneAt(pose, index, hkaPose.PropagateOrNot.DontPropagate);
            if(bone == null) return;
            bases[index] = *bone;
        }
        PutMove(body, pose, new(neck, default, kept.NeckDelta), touched);
        PutMove(body, pose, new(head, default, kept.HeadDelta), touched);
        // (the face's, hair's, ears' skeletons hung on the head: with it)
        MoveHungSkeletons(actor, pose.Live, bases);
        // (the legs' and the turn's record of these bones kept true to what's drawn)
        foreach(var index in tree) {
            var bone = BoneAt(pose, index, hkaPose.PropagateOrNot.DontPropagate);
            if(bone == null) continue;
            if(body.Last.TryGetValue(index, out var last) && last.Valid && SameBone(last.Result, bases[index]))
                body.Last[index] = new Written { Valid = true, Base = last.Base, Result = *bone };
            if(twistWritten.TryGetValue(actor, out var turned) && turned.TryGetValue(index, out var mine) && SameBone(mine.Result, bases[index]))
                turned[index] = (mine.Base, *bone);
        }
    }
}
