using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Numerics;
using Ape.Posing;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace GrabbySlappy;

// Arms and legs posed by APE (Ape/Posing): the arm for a hand that's put somewhere - a sign, a toy, a prop, the phone, a hold
// of anything that isn't skin (Hands.cs) - and a limb bent to a spot. What's worked out is all APE's; here the live pose's
// bones are only read and turned. (A hand on the skin: ArmHold.cs, APE's too - one it doesn't take is placed by this.)
internal sealed partial class Arms {
    /// <summary>A hold goes on from the arm last shown. Only that one advances the elbow and wrist.</summary>
    internal struct PutPalm {
        public PutPalm() { }
        private ArmPlaceHistory history;
        private Quaternion collar = Quaternion.Identity, nextCollar = Quaternion.Identity;

        /// <summary>The body's been put somewhere else, turned round so much: where the arm was shown is nowhere on it now. Going on from there it got stuck on its way, the elbow up before the chest for good.</summary>
        internal void Moved(Quaternion turn) => (history, collar, nextCollar) = (default, turn * collar * Quaternion.Conjugate(turn), turn * nextCollar * Quaternion.Conjugate(turn));
    }

    /// <summary>A sign, toy, phone or prop gives the wrist itself. Keep its swing and roll as long as it's up.</summary>
    internal sealed class PutArm {
        private readonly ArmPlaceState state = new();
        private ArmBones? shown;
        private int frame = -100;

        /// <summary>What it had is forgotten: the elbow goes straight where it's asked, not at its own pace.</summary>
        public void Reset() => state.Reset();

        public PlacedArm Solve(ArmBones arm, in ArmHang hang, in ArmAsked asked) {
            if(renderFrame - frame is < 0 or > 5 || shown != arm) state.Reset();
            var seconds = frame == renderFrame ? 0 : lastDt;
            (frame, shown) = (renderFrame, arm);
            return ArmPlacer.Solve(arm, hang, asked, state, seconds);
        }
    }

    internal static PutArm PutArmOf(Dictionary<nint, PutArm> kept, nint actor) {
        if(!kept.TryGetValue(actor, out var arm)) kept[actor] = arm = new PutArm();
        return arm;
    }

    /// <summary>(UI) Always from a live pose: the skeleton asked for in the bone update may be gone already.</summary>
    internal static unsafe Rig.ArmPair? PrepareArmRig(nint actor) {
        var pose = Pose(actor, out _);
        if(pose == null) return null;
        var rig = Skeletons.Of(pose);
        rig.PrepareArms();
        return rig.PlacedArms;
    }

    /// <summary>The arm by the pose's own bone numbers. A new skeleton waits for the UI, even mid-redraw.</summary>
    internal static ArmBones? ArmBonesOf(Body body, PoseView pose, int side) => ArmPairOf(body, pose)?[side];

    private static unsafe Rig.ArmPair? ArmPairOf(Body body, PoseView pose) {
        var rig = body.Rig is { } had && had.IsNow(pose.Skeleton) ? had : FindRig(pose.Skeleton, make: false);
        if(rig?.PlacedArms is not { } pair) {
            body.AskForArms();
            return null;
        }
        if(body.Rig != rig) BoneNames(body, pose);
        return pair;
    }

    internal const float ArmBoneMost = 2f;   // (longer than this, an arm bone was read wrong)

    /// <summary>The arm as the pose has it (model space), and its collarbone's turn.</summary>
    internal static unsafe bool ReadArm(PoseView pose, ArmBones arm, out ArmTurns turns, out Quaternion collar) {
        turns = default;
        collar = Quaternion.Identity;
        if(!Read(pose, arm.Chest, out _, out var chest) || !Read(pose, arm.Collar, out _, out collar) || !Read(pose, arm.Upper, out var shoulder, out var upper) ||
           !Read(pose, arm.Fore, out var elbow, out var fore) || !Read(pose, arm.Hand, out var wrist, out var hand)) return false;
        turns = new ArmTurns(chest, shoulder, upper, elbow, fore, wrist, hand);
        return float.IsFinite((shoulder + elbow + wrist).LengthSquared()) && Vector3.Distance(shoulder, elbow) is > 1e-3f and < ArmBoneMost && Vector3.Distance(elbow, wrist) is > 1e-3f and < ArmBoneMost;
    }

    /// <summary>A bone turned to <paramref name="to"/> (model space) where it is, with all that hangs on it.</summary>
    internal static unsafe void TurnTo(Body body, PoseView pose, int bone, Quaternion to, BoneSet touched) {
        if(float.IsFinite(to.LengthSquared()) && Read(pose, bone, out var at, out var now)) RotateSubtree(body, pose, bone, at, Quaternion.Normalize(to * Quaternion.Inverse(now)), touched);
    }

    /// <summary>The palm's facing (model space), from the knuckles: out of the palm, the way the fingers curl.</summary>
    internal static unsafe bool PalmOf(Body body, PoseView pose, int side, out Vector3 normal, out Vector3 fingers, out Vector3 palmCentre) {
        normal = fingers = palmCentre = default;
        if(!Read(pose, BoneIndex(body, pose, side == 0 ? PinChains.HandL : PinChains.HandR), out var wrist, out _) ||
            !Read(pose, BoneIndex(body, pose, side == 0 ? "j_naka_a_l" : "j_naka_a_r"), out var middle, out _) ||
            !Read(pose, BoneIndex(body, pose, side == 0 ? "j_hito_a_l" : "j_hito_a_r"), out var index, out _) ||
            !Read(pose, BoneIndex(body, pose, side == 0 ? "j_ko_a_l" : "j_ko_a_r"), out var little, out _)) return false;
        var palm = PalmRest.From(side == 0 ? MotionSide.Left : MotionSide.Right, wrist, middle, index, little);
        (normal, fingers, palmCentre) = (palm.Normal, palm.Along, palm.Centre);
        return normal != Vector3.Zero;
    }

    /// <summary>...the hand turned so (model space).</summary>
    internal static unsafe (float Swing, Vector2 Room) PlaceArm(Body body, PoseView pose, int side, Vector3 wrist, Quaternion hand, Vector3 elbowWay, float swing, PutArm keep, BoneSet touched, bool pulled = true) {
        if(ArmBonesOf(body, pose, side) is not { } arm || !ReadArm(pose, arm, out var now, out var collar)) return default;
        var placed = keep.Solve(arm, HangOf(now, collar), new ArmAsked(wrist, hand, elbowWay, swing / (MathF.PI / 180), pulled));
        return WriteArm(body, pose, arm, placed, touched) ? SwingOf(placed) : default;
    }

    internal static (float Swing, Vector2 Room) SwingOf(in PlacedArm placed) {
        const float rad = MathF.PI / 180;
        return (placed.Swing * rad, new Vector2(placed.Room.In, placed.Room.Out) * rad);
    }

    // At full fold the wrist no longer says which way the elbow can swing. Each use has its own resting axis.
    private static Vector3 ElbowOffset(Vector3 shoulder, Vector3 elbow, Vector3 wrist, Vector3 folded) {
        var line = wrist - shoulder;
        return new ArmTurns { Elbow = elbow - shoulder, Wrist = line.LengthSquared() > 1e-10f ? line : folded }.Off;
    }

    internal static unsafe ArmJoints ArmJointsOf(PoseView pose, int upper, int fore, int hand, Quaternion heading, (float Swing, Vector2 Room)? swung = null) {
        if(!Read(pose, upper, out var a, out _) || !Read(pose, fore, out var b, out _) || !Read(pose, hand, out var c, out _)) return default;
        var off = ElbowOffset(a, b, c, Vector3.UnitZ);
        return new ArmJoints(a, b, c, Vector3.Transform(SafeNormal(off, -Vector3.UnitY), Quaternion.Inverse(heading)), renderFrame, swung?.Swing ?? 0, swung?.Room);
    }

    /// <summary>The arm bent from where it is to a spot, its elbow toward <paramref name="elbowWay"/>: the hand stays on the forearm as it is,
    /// and so does every twist the arm has of its own.</summary>
    internal static unsafe void BendArm(Body body, hkaPose* pose, int side, Vector3 wrist, Vector3 elbowWay, BoneSet touched) {
        if(ArmBonesOf(body, pose, side) is not { } arm || !ReadArm(pose, arm, out var now, out var collar)) return;
        var hang = HangOf(now, collar);
        var hand = Quaternion.Normalize(Quaternion.Inverse(now.Fore) * now.Hand);
        var off = ElbowOffset(now.Shoulder, now.Elbow, now.Wrist, -Vector3.UnitY);
        var was = ArmPlacer.Bend(arm, hang, now.Wrist, off.LengthSquared() > 1e-6f ? off : elbowWay, hand);
        var to = ArmPlacer.Bend(arm, hang, wrist, elbowWay, hand);
        if(!was.Found || !to.Found || !ArmSound(was) || !ArmSound(to)) return;
        var helped = Read(pose, arm.ElbowHelper, out _, out var helper);
        TurnTo(body, pose, arm.Upper, to.Arm.Upper * Quaternion.Inverse(was.Arm.Upper) * now.Upper, touched);
        TurnTo(body, pose, arm.Fore, to.Arm.Fore * Quaternion.Inverse(was.Arm.Fore) * now.Fore, touched);
        if(helped) TurnTo(body, pose, arm.ElbowHelper, to.ElbowHelper * Quaternion.Inverse(was.ElbowHelper) * helper, touched);
    }

    internal static ArmHang HangOf(in ArmTurns now, Quaternion collar) =>
        new(now.Chest, collar, now.Shoulder, Vector3.Distance(now.Shoulder, now.Elbow), Vector3.Distance(now.Elbow, now.Wrist));

    /// <summary>Follow limits the drop along Y. For a phone that's the chest's Y, even lying down.</summary>
    internal static Quaternion PhoneCollar(Quaternion chest, Vector3 shoulderWay, Vector3 goal, float share, float most, bool looking, bool sticking) {
        var back = Quaternion.Inverse(chest);
        var hang = new ArmHang { Shoulder = Vector3.Transform(shoulderWay, back) };
        var toward = Vector3.Transform(goal, back);
        if(looking) share *= 1 + .15f * Math.Clamp(SafeNormal(toward, hang.Shoulder).Y - hang.Shoulder.Y, 0, 1);
        if(sticking) share *= .25f;   // (the arm hangs down by the body)
        var rule = new CollarRule(Vector3.UnitY, Math.Clamp(share, 0, 1), .25f, Math.Clamp(most, 0, 60));
        var turn = ArmPlacer.Follow(hang, Vector3.Zero, toward, rule, Quaternion.Identity, 1);
        // An exact identity leaves the collar and its subtree untouched.
        return turn == Quaternion.Identity ? turn : Quaternion.Normalize(chest * turn * back);
    }

    /// <summary>Every turn of a worked out arm is a number: with one that isn't, none of it gets to the bones.</summary>
    private static bool ArmSound(in PlacedArm placed) => float.IsFinite(placed.Arm.Upper.LengthSquared() + placed.Arm.Fore.LengthSquared() + placed.Arm.Hand.LengthSquared() +
        placed.ShoulderHelper.LengthSquared() + placed.ElbowHelper.LengthSquared() + placed.WristHelper.LengthSquared());

    private static unsafe bool WriteArm(Body body, PoseView pose, ArmBones arm, in PlacedArm placed, BoneSet touched) {
        if(!placed.Found || !ArmSound(placed)) return false;   // (a number gone wrong: the arm as it is)
        TurnTo(body, pose, arm.Upper, placed.Arm.Upper, touched);
        TurnTo(body, pose, arm.Fore, placed.Arm.Fore, touched);
        TurnTo(body, pose, arm.ShoulderHelper, placed.ShoulderHelper, touched);
        TurnTo(body, pose, arm.ElbowHelper, placed.ElbowHelper, touched);
        TurnTo(body, pose, arm.WristHelper, placed.WristHelper, touched);
        TurnTo(body, pose, arm.Hand, placed.Arm.Hand, touched);
        return true;
    }
}

internal sealed partial class Body {

    private (Rig.ArmPair Pair, Ape.BodyShape Shape, ObstacleBody Body)? measuredArms;

    internal int PrepareObstacles(Rig.ArmPair pair, Ape.BodyShape? shape) {
        if(shape == null) measuredArms = null;
        else if(measuredArms is not { } had || had.Pair != pair || had.Shape != shape)
            measuredArms = (pair, shape, ObstacleBody.Prepare(pair.Pose, shape));
        return Math.Max(pair.Bare.Capacity, ObstaclesFor(pair).Capacity);
    }

    internal ObstacleBody ObstaclesFor(Rig.ArmPair pair) => measuredArms is { } had && had.Pair == pair ? had.Body : pair.Bare;

    private bool armsAsked;
    internal void AskForArms() => armsAsked = true;
    internal void PrepareArmsAsked() {
        if(!armsAsked) return;
        armsAsked = false;
        PrepareArmRig(Actor);
    }
}

internal sealed unsafe partial class Rig {
    internal sealed class ArmPair(PoseRig pose) {
        internal PoseRig Pose { get; } = pose;
        internal ArmBlend Blend { get; } = new(pose);
        internal ObstacleBody Bare { get; } = ObstacleBody.Prepare(pose);
        private readonly ArmBones? left = ArmBones.For(pose, PinChains.HandL), right = ArmBones.For(pose, PinChains.HandR);
        internal ArmBones? this[int side] => side == 0 ? left : right;
        private readonly FingerBones? leftFingers = FingersOn(pose, MotionSide.Left), rightFingers = FingersOn(pose, MotionSide.Right);
        internal FingerBones? Fingers(int side) => side == 0 ? leftFingers : rightFingers;
        private static FingerBones? FingersOn(PoseRig pose, MotionSide side) => HandRig.For(pose, side) is { } hand ? new(pose, hand) : null;
    }

    internal ArmPair? PlacedArms { get; private set; }

    internal void PrepareArms() {
        if(PlacedArms != null) return;
        var names = Names;
        var count = Math.Min(At->Bones.Length, Math.Min(At->ParentIndices.Length, At->ReferencePose.Length));
        var bones = ImmutableArray.CreateBuilder<RigBone>(count);
        for(var i = 0; i < count; i++) {
            var rest = At->ReferencePose[i];
            // (of two with one name the first is the one, as everywhere here)
            var name = At->Bones[i].Name.String is { } own && names.TryGetValue(own, out var first) && first == i ? own : $"#{i}";
            bones.Add(new RigBone(name, At->ParentIndices[i], new MotionTransform(ToVector(rest.Translation),
                Quaternion.Normalize(new Quaternion(rest.Rotation.X, rest.Rotation.Y, rest.Rotation.Z, rest.Rotation.W)), Vector3.One)));
        }
        PlacedArms = new ArmPair(new PoseRig("live", bones.MoveToImmutable()));
    }
}
