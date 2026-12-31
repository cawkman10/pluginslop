using System;
using System.Collections.Generic;
using System.Numerics;
using Ape.Posing;
using FFXIVClientStructs.Havok.Animation.Rig;

namespace PhoneSelfie;

/// <summary>An arm to where its hand goes, and the fingers as an example has them.</summary>
internal sealed unsafe class HandWork {
    /// <summary>How much of a turn of the back each of its joints takes.</summary>
    internal static readonly float[] TwistShare = { 0.3f, 0.35f, 0.35f };

    // each joint's direction in the hand frame (F, N, S)
    private static readonly (string Joint, string Next, Vector3 Way)[] GripJoints = {
        ("j_hito_a", "j_hito_b", new(0.734f, 0.628f, 0.256f)), ("j_hito_b", "iv_hito_c", new(-0.257f, 0.965f, 0.047f)),
        ("j_naka_a", "j_naka_b", new(0.76f, 0.631f, 0.154f)), ("j_naka_b", "iv_naka_c", new(-0.153f, 0.987f, 0.052f)),
        ("j_kusu_a", "j_kusu_b", new(0.732f, 0.681f, 0.019f)), ("j_kusu_b", "iv_kusu_c", new(-0.042f, 0.999f, -0.003f)),
        ("j_ko_a", "j_ko_b", new(0.748f, 0.656f, -0.102f)), ("j_ko_b", "iv_ko_c", new(0.123f, 0.989f, -0.081f)),
        ("j_oya_a", "j_oya_b", new(0.717f, 0.697f, -0.007f)),
    };

    /// <summary>The palm's facing, the way the fingers go, the palm's middle (model space).</summary>
    internal bool PalmNormal(Body body, PoseView pose, int side, out Vector3 normal, out Vector3 fingers, out Vector3 palmCentre) =>
        PalmOf(body, pose, side, out normal, out fingers, out palmCentre);

    /// <summary>The arm to a hand that's put somewhere (model space): the wrist there, the fingers and the palm those ways, the elbow
    /// toward <paramref name="elbowWay"/> - and swung out from there by <paramref name="swing"/> (radians), as far as the shoulder and the
    /// wrist stay natural. Given back: the swing it really has, and how far it could go in and out.</summary>
    internal (float Swing, Vector2 Room) PlaceArm(Body body, hkaPose* pose, int side, Vector3 wrist, Vector3 fingersWay, Vector3 palmWay, Vector3 elbowWay, float swing, PutArm keep, HashSet<int> touched) {
        if(!Read(pose, BoneIndex(body, pose, side == 0 ? PinChains.HandL : PinChains.HandR), out _, out var hand)) return default;
        if(PalmNormal(body, pose, side, out var palm, out var fingers, out _) && TurnFrame(fingers, palm, fingersWay, palmWay) is var turn && float.IsFinite(turn.LengthSquared())) hand = Quaternion.Normalize(turn * hand);
        return Arms.PlaceArm(body, pose, side, wrist, hand, elbowWay, swing, keep, touched);
    }

    /// <summary>The arm's first bone: the collarbone, or the upper arm where there's none.</summary>
    internal int ArmTop(Body body, PoseView pose, int side, int upper) => HandSetBones.ArmTop(body, pose, side, upper);

    /// <summary>The hand's frame now (model space): fingers, palm facing, side.</summary>
    internal unsafe bool HandFrame(Body body, PoseView pose, int side, out Vector3 f, out Vector3 n, out Vector3 sAxis) {
        f = n = sAxis = default;
        if(!PalmNormal(body, pose, side, out n, out var fingers, out _)) return false;
        f = Vector3.Normalize(fingers);
        sAxis = Vector3.Cross(n, f);
        return true;
    }

    /// <summary>The fingers closed round something: each joint aimed the way it pointed in the example.</summary>
    internal void GripFingersPose(Body body, PoseView pose, int side, HashSet<int> touched, float open) =>
        PoseFingers(body, pose, side, touched, open, GripJoints);

    /// <summary>The fingers' joints aimed as in an example.</summary>
    internal void PoseFingers(Body body, PoseView pose, int side, HashSet<int> touched, float open, (string Joint, string Next, Vector3 Way)[] joints) {
        if(!HandFrame(body, pose, side, out var f, out var n, out var sAxis)) return;
        if(FingersOf(body, pose, side) is not { } hand) return;
        var mirror = side == 0 ? -1f : 1f;   // the grip was taken from a right hand
        hand.Clear();
        foreach(var (joint, next, way) in joints) {
            var bone = hand.Bone(FingerBones.Of(joint));
            if(bone < 0 || hand.Bone(FingerBones.Of(next)) < 0) continue;
            hand.Ways[bone] = Vector3.Normalize(f * way.X + n * way.Y + sAxis * way.Z * mirror);
        }
        if(open > 0) HandShapes.Loosen(hand.Hand, hand.Ways, f, 1 - open * 0.55f);
        hand.Aim(body, pose, touched);
        // the thumb: exactly as in the example pose (its roll too, which no aiming gets right)
        if(joints == GripJoints) ExactThumb(body, pose, side, side == 1 ? ThumbRight : ThumbLeft, touched);
    }

    private static readonly Quaternion[] ThumbRight = { new(0.2265f, -0.0035f, 0.0935f, 0.9695f), new(0.4295f, 0.3481f, -0.1083f, 0.8262f) };
    private static readonly Quaternion[] ThumbLeft = Array.ConvertAll(ThumbRight, q => new Quaternion(q.X, -q.Y, -q.Z, q.W));   // mirrored

    /// <summary>Sets the thumb's two joints exactly as in an example pose (relative to the hand as it is now).</summary>
    private static void ExactThumb(Body body, PoseView pose, int side, Quaternion[] example, HashSet<int> touched) {
        if(FingersOf(body, pose, side) is not { } hand) return;
        hand.Clear();
        for(var j = 0; j < example.Length; j++) if(hand.Bone((HandFinger.Thumb, j)) is >= 0 and var bone) hand.Turns[bone] = example[j];
        hand.Turn(body, pose, touched);
    }

    /// <summary>The fingers put the way a sign has them, in the hand's frame now.</summary>
    internal void PoseSignFingers(Body body, PoseView pose, int side, float[] shape, HashSet<int> touched) {
        if(HandFrame(body, pose, side, out var f, out var n, out var sAxis)) PutFingers(body, pose, side, shape, f, n, sAxis, touched);
    }
}
