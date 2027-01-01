using System;
using System.Collections.Generic;
using System.Numerics;
using Ape.Posing;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace GrabbySlappy;

/// <summary>Poses the hands of one character on whatever they hold: where the palm goes (HandPoserAim.cs), the arm to it, the fingers
/// round it (HandPoserFingers.cs), the upper body after them (HandPoserTorso.cs). What's eased from one frame to the next is its own: the hands you see have one,
/// the ghost of the hand under the mouse another. <paramref name="glance"/>: the ghost's, it leaves nothing on a measured body.</summary>
internal sealed unsafe partial class HandPoser(Settings config, Perf perf, Pairs pairs, Func<bool> fighting, Scene scene,     HandDemo handDemo, HandFrame handFrame, Phone phone, PhoneBodies phoneBodies) {
    private const float SkinTouch = 0.002f;                                  // the hand's own skin this far off the part's

    /// <summary>The palm's facing (PalmOf) - the other way, if that's how you've set it.</summary>
    internal unsafe bool PalmNormal(Body body, PoseView pose, int side, out Vector3 normal, out Vector3 fingers, out Vector3 palmCentre) {
        if(!PalmOf(body, pose, side, out normal, out fingers, out palmCentre)) return false;
        if(config.FlipPalm) normal = -normal;
        return true;
    }

    /// <summary>The arm to a hand that's put somewhere (model space): the wrist there, the fingers and the palm those ways, the elbow
    /// toward <paramref name="elbowWay"/> - and swung out from there by <paramref name="swing"/> (radians), as far as the shoulder and the
    /// wrist stay natural. Given back: the swing it really has, and how far it could go in and out.</summary>
    /// <param name="pulled">Its elbow can be dragged. Else how far it could go isn't looked for: that's most of what an arm takes.</param>
    internal unsafe (float Swing, Vector2 Room) PlaceArm(Body body, hkaPose* pose, int side, Vector3 wrist, Vector3 fingersWay, Vector3 palmWay, Vector3 elbowWay, float swing, PutArm keep, BoneSet touched, bool pulled = true) {
        if(!Read(pose, BoneIndex(body, pose, side == 0 ? PinChains.HandL : PinChains.HandR), out _, out var hand)) return default;
        if(PalmNormal(body, pose, side, out var palm, out var fingers, out _) && TurnFrame(fingers, palm, fingersWay, palmWay) is var turn && float.IsFinite(turn.LengthSquared())) hand = Quaternion.Normalize(turn * hand);
        return Arms.PlaceArm(body, pose, side, wrist, hand, elbowWay, swing, keep, touched, pulled);
    }

    /// <summary>Where an arm's posed from (HandSetBones).</summary>
    internal unsafe int ArmTop(Body body, PoseView pose, int side, int upper) => HandSetBones.ArmTop(body, pose, side, upper);
}
