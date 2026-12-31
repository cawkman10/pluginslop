using System;
using System.Collections.Generic;
using System.Numerics;
using Ape.Posing;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace PhoneSelfie;

/// <summary>A sign's arm: how far it's up, and where its movement has got to.</summary>
internal sealed class SignArm(int side, SignChoice choice) {
    internal int Side { get; } = side;
    internal PutArm Put { get; } = new();
    internal float[] Shape { get; } = GestureShape(choice.Kind, side);
    private readonly float[] startShape = GestureShape(choice.Kind, side);
    private readonly float[]? accentShape = AccentShape(choice.Kind, side);
    internal SignChoice Choice { get; private set; } = choice;
    internal SignPlace Place { get; } = new();
    internal float Pitch { get; private set; }
    private float time, travel;
    private readonly ArmRise rise = new();
    internal float Weight => rise.At;
    internal float Share => rise.Share;
    /// <summary>Where the hand was last held, off the shoulder in the body's frame (arm lengths): kept there on its way down.</summary>
    internal (Vector3 Spot, Vector3 Fingers, Vector3 Palm)? Held;

    internal void Step(float dt, bool lowering, SignChoice? request) {
        if(!lowering && request != null) Choice = request;
        var first = Weight == 0;
        // (down for another sign: quicker)
        rise.Step(dt, !lowering, lowering ? request != null ? .30f : .50f : .54f);
        time += dt;
        var target = GestureTarget(Choice, time);
        var k = first ? 1f : 1 - MathF.Exp(-dt * 20);
        Place.Side += (target.Offset.X - Place.Side) * k;
        Place.Up += (target.Offset.Y - Place.Up) * k;
        Place.Dist += (target.Offset.Z - Place.Dist) * k;
        Place.Turn = target.Turn;
        Place.Tilt += (target.Tilt - Place.Tilt) * k;
        Pitch += (target.Pitch - Pitch) * k;
        travel += (target.Travel - travel) * k;
        if(accentShape != null) for(var i = 0; i < Shape.Length; i++) Shape[i] = startShape[i] + (accentShape[i] - startShape[i]) * travel;
    }
}

/// <summary>The hand the phone leaves free: its sign, held up beside your face where the lens sees it.</summary>
internal sealed unsafe class FreeHandSign(Settings config, Phone phone, PhoneBodies phoneBodies, PhoneFaces faces, HandWork handPoser, BoneStarts after) {
    private SignArm? arm;
    private nint whose;

    internal void Forget() => arm = null;
    /// <summary>The hand's up, or on its way down.</summary>
    internal bool Up => arm != null;

    /// <summary>(Bone update, after the phone's arm.)</summary>
    internal void Apply() {
        var me = SelfActor()?.Address ?? 0;
        if(me != whose) (arm, whose) = (null, me);
        if(me == 0) return;
        var side = 1 - phone.SideOf(me);
        var want = config.Enabled && phone.IsOut ? faces.Sign : null;
        if(want?.Kind == Gesture.None) want = null;
        if(arm != null && arm.Side != side) arm = null;   // (that hand has the phone now)
        if(arm == null) {
            if(want == null) return;
            arm = new SignArm(side, want);
        }
        var lowering = want == null || want.Kind != arm.Choice.Kind;
        arm.Step(Math.Clamp(lastDt, 0, .1f), lowering, want);
        var done = lowering && arm.Weight <= 0;
        Pose(me, arm, done);
        if(done) { arm = null; return; }
        RecordPre(me);
        Follow(me);
    }

    private void Pose(nint actor, SignArm raised, bool done) {
        var pose = Skeletons.Pose(actor, out _);
        if(pose == null || pose->ModelInSync == 0 || !Root(actor, out _, out _, out _)) return;
        var body = HandBody(actor);
        var side = raised.Side;
        if(!done && ArmBonesOf(body, pose, side) == null) return;
        var s = SideName[side];
        int upper = BoneIndex(body, pose, Sided.Bone("j_ude_a_", s)), fore = BoneIndex(body, pose, Sided.Bone("j_ude_b_", s)), hand = BoneIndex(body, pose, Sided.Bone("j_te_", s));
        int chestIndex = BoneIndex(body, pose, "j_sebo_c"), headIndex = BoneIndex(body, pose, "j_kao");
        if(upper < 0 || fore < 0 || hand < 0 || headIndex < 0) return;
        if(after.Posed(actor, hand) || after.Posed(actor, fore)) return;
        // (the phone's arm turns the chest, and has just done so)
        var withPhone = phoneBodies.InPhonePose(actor);
        var top = handPoser.ArmTop(body, pose, side, upper);
        using var lent1 = Spare.Set(out HashSet<int> touched);
        using var lent2 = Spare.Map(out Dictionary<int, hkQsTransformf> starts);
        foreach(var index in Subtree(body, pose, top)) {
            var bone = BoneAt(pose, index, hkaPose.PropagateOrNot.DontPropagate);
            if(bone == null) continue;
            var start = after.StartAfterHands(body, actor, index, *bone);
            // The phone has already moved the chest and both shoulders. Keep
            // that transform for the solve, but remember the unposed base.
            if(!withPhone) *bone = start;
            starts[index] = start;
        }
        if(done) {
            foreach(var index in starts.Keys) if(!after.Posed(actor, index) && !Lowered(actor, index)) body.Last.Remove(index);
            return;
        }
        // (the arm and hand from the skeleton's own rest, off the shoulder as animated - not the animation's twists)
        ResetToReference(body, pose, upper, touched);
        if(!Read(pose, headIndex, out var head, out _) || !Read(pose, upper, out var shoulder, out _)
           || !Read(pose, fore, out var elbow, out _) || !Read(pose, hand, out var wrist, out _)) return;
        // (the body's way round: the chest's, as animated)
        var heading = Quaternion.Identity;
        if(chestIndex >= 0 && Read(pose, chestIndex, out _, out var chestTurn)) heading = Quaternion.Normalize(chestTurn * Quaternion.Inverse(RestTurn(pose, chestIndex)));
        var bodyWay = Quaternion.Inverse(heading);
        Vector3 Body(Vector3 v) => Vector3.Transform(v, heading);
        var outward = side == 0 ? 1f : -1f;   // (model +X: the character's left)
        var length = MathF.Max(.001f, Vector3.Distance(shoulder, elbow) + Vector3.Distance(elbow, wrist));
        var handLength = handPoser.PalmNormal(body, pose, side, out _, out var fingersNow, out _) ? fingersNow.Length() : 0.08f;
        Vector3 spot, fingersWay, palmWay;
        var edit = SignEditDefaults.TryGetValue(SignEditKey(raised.Choice.Kind, side, true), out var usual) && SignEditRead(usual) is { } its ? its : SignEditData.None;
        if(phone.IsOut || raised.Held is not { } kept) {
            var place = raised.Place;
            var relative = new SignPlace {
                Side = (.29f + .2f * place.Side) * length,
                Up = (.18f * place.Up - .14f) * length,
                Dist = .085f * length,
                Tilt = place.Tilt, Turn = place.Turn
            };
            (spot, fingersWay, palmWay) = PhoneSignGoal(actor, head, heading, outward, handLength, relative);
            // Preserve the wrist pitch of signs such as thumbs up and
            // finger guns, relative to the image instead of the torso.
            var untwisted = Vector3.Transform(palmWay, Degrees(fingersWay, -outward * place.Turn));
            var pitch = Degrees(SafeNormal(Vector3.Cross(fingersWay, untwisted), Vector3.UnitX), raised.Pitch);
            fingersWay = Vector3.Transform(fingersWay, pitch);
            palmWay = Vector3.Transform(palmWay, pitch);
            spot -= fingersWay * handLength * (raised.Pitch > 45 ? .95f : .6f);
            spot = ArmPlacer.Within(shoulder, spot, .97f * length);
            if(!edit.Nothing) {
                spot = ArmPlacer.Within(shoulder, spot + Body(edit.Move * length), .97f * length);
                var twist = Quaternion.Normalize(heading * edit.Turn * bodyWay);
                fingersWay = Vector3.Transform(fingersWay, twist);
                palmWay = Vector3.Transform(palmWay, twist);
            }
            raised.Held = (Vector3.Transform(spot - shoulder, bodyWay) / length, Vector3.Transform(fingersWay, bodyWay), Vector3.Transform(palmWay, bodyWay));
        } else (spot, fingersWay, palmWay) = (shoulder + Body(kept.Spot * length), Body(kept.Fingers), Body(kept.Palm));
        var local = Vector3.Transform(spot - shoulder, bodyWay) / length;
        var pole = Body(SignElbowPole(raised.Choice.Kind, outward));
        if(edit.Elbow != Vector3.Zero) pole = SafeNormal(pole, Body(-Vector3.UnitY)) + Body(edit.Elbow);
        if(top != upper && Read(pose, top, out var collar, out _)) {
            var swing = SignShoulder(local.Y, local.Z, outward, false);
            RotateSubtree(body, pose, top, collar, heading * swing * bodyWay, touched);
        }
        handPoser.PlaceArm(body, pose, side, spot, fingersWay, palmWay, pole, edit.Swing, raised.Put, touched);
        handPoser.PoseSignFingers(body, pose, side, raised.Shape, touched);
        if(raised.Weight < 1) BlendArmRise(body, pose, Subtree(body, pose, top), fore, hand, starts, touched, raised.Weight);
        if(config.CancelArmChanges && BodyFor(actor).LocalDelta != null && CancelAfterUs(BodyFor(actor), body, pose, upper, hand, out _, fingers: false, share: raised.Share))
            foreach(var index in Subtree(body, pose, upper)) touched.Add(index);
        foreach(var (index, start) in starts) {
            var bone = BoneAt(pose, index, hkaPose.PropagateOrNot.DontPropagate);
            if(bone != null) after.RememberAfterHands(body, actor, index, start, *bone, touched.Contains(index));
        }
        after.Claim(actor).UnionWith(touched);
    }

    private (Vector3 Spot, Vector3 Fingers, Vector3 Palm) PhoneSignGoal(nint actor, Vector3 head,
        Quaternion heading, float side, float hand, SignPlace place) {
        var face = head + Vector3.Transform(new Vector3(0, .054f, .078f), heading);
        var shot = phone.ShotFor(actor, true);
        var lens = head + Vector3.Transform(shot.Offset, heading);
        var way = SafeNormal(lens - face, Vector3.Transform(Vector3.UnitZ, heading));
        var vertical = Vector3.Transform(Vector3.UnitY, heading);
        float fov = 0;
        if(shot.Lens is { } view && Root(actor, out var origin, out var rot, out var scale)) {
            var inv = Quaternion.Inverse(rot);
            lens = Vector3.Transform(view.Eye - origin, inv) / scale;
            way = SafeNormal(Vector3.Transform(view.Way, inv) / scale, way);
            vertical = Vector3.Transform(view.Up, inv);
            fov = view.Fov;
        }
        return CameraSignGoal(face, lens, way, vertical, side, hand, fov, place, shot.Aspect);
    }

    internal static (Vector3 Spot, Vector3 Fingers, Vector3 Palm) CameraSignGoal(Vector3 face, Vector3 lens,
        Vector3 way, Vector3 vertical, float side, float hand, float fov, SignPlace place, float aspect = 16f / 9) {
        var (right, up) = PhoneAxes(-way, vertical);
        var depth = MathF.Max(.08f, Vector3.Dot(lens - face, way));
        var forward = MathF.Min(place.Dist, depth * .32f);
        var lateral = place.Side;
        var lift = place.Up;
        if(fov > 0) {
            var half = (depth - forward) * MathF.Tan(.5f * fov);
            // Reserve room for the knuckles in the active crop. Use the
            // lens centre for the clamp so panning doesn't lose the sign.
            var halfWidth = half * aspect;
            var margin = MathF.Max(.55f * halfWidth, halfWidth - .7f * hand);
            var pan = Vector3.Dot(face - lens, right) * side;
            lateral = Math.Clamp(lateral + pan, -margin, margin) - pan;
            lift = Math.Clamp(lift, -half * .65f, MathF.Max(0, half - hand * 1.55f));
        }
        var spot = face + way * forward + right * (side * lateral) + up * lift;
        var fingers = Vector3.Transform(up, Degrees(way, -side * place.Tilt));
        var toLens = lens - spot;
        var palm = SafeNormal(toLens - fingers * Vector3.Dot(toLens, fingers), way);
        palm = Vector3.Transform(palm, Degrees(fingers, side * place.Turn));
        return (spot, fingers, palm);
    }
}

/// <summary>Where a sign's held (the flex: Side - out along the upper arm, Up - up along the forearm, Dist - forward).</summary>
public sealed class SignPlace {
    public float Dist, Side, Up, Turn, Tilt;
}
