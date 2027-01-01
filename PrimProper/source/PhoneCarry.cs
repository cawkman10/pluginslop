using System;
using System.Collections.Generic;
using System.Numerics;
using Ape.Posing;
using FFXIVClientStructs.Havok.Animation.Rig;

namespace GrabbySlappy;

// The phone while someone's carried. The carry puts both bodies where they go late in the frame: the phone's held after
// it, by either of them, from the body as it's lying or hanging then - the back left to the carry, and the hand kept out
// of the other one. And what's tied to a hand - a leash, a balloon's string - goes on it last of all, wherever a phone's
// turn, a carry, a kiss or a crouch has taken the hand and whoever's on the other end.
internal sealed partial class PhonePoser {

    /// <summary>Which hand of theirs has a phone in it just now (the phone's got that arm): 0, 1 - or -1.</summary>
    internal int CarryPhoneSide(nint actor) => phoneBodies.Weight(actor) is > 0 ? phone.SideOf(actor) : -1;

    internal bool InCarry(nint who) {
        return scene.InCarryPose(who) || scene.Carries.Moves(who);
    }

    /// <summary>A fist (model space) kept out of whoever's carrying them, or carried by them.</summary>
    private unsafe Vector3 StickGripInCarry(nint actor, Vector3 grip, float scale, Vector3 rootAt, Quaternion rootTurn, Vector3 rootScale, Vector3 outside) {
        Span<Ape.Sweep> limbs = stackalloc Ape.Sweep[4];
        var undo = Quaternion.Inverse(rootTurn);
        foreach(var c in scene.Carries) {
            if(c.Drag || c.Weight <= .001f || c.Carrier != actor && c.Carried != actor) continue;
            var other = c.Carrier == actor ? c.Carried : c.Carrier;
            if(!ObjectAlive(other) || !Root(other, out var at, out var turn, out var size)) continue;
            var pose = Pose(other, out _);
            if(pose == null || pose->ModelInSync == 0) continue;
            var body = HandBody(other);
            // The radii already go by the holder's arm. Only the ends come from the other body.
            Vector3 Here(Vector3 model) => Vector3.Transform(at + Vector3.Transform(model * size, turn) - rootAt, undo) / rootScale;
            var count = StickThighs(body, pose, scale, limbs);
            for(var i = 0; i < count; i++) {
                var thigh = limbs[i];
                limbs[i] = thigh with { A = Here(thigh.A), B = Here(thigh.B) };
            }
            if(Read(pose, BoneIndex(body, pose, "j_kosi"), out var hips, out _) && Read(pose, BoneIndex(body, pose, "j_kubi"), out var neck, out _)) {
                var top = Here(neck);
                limbs[count++] = new(Here(hips), top, .22f * scale, .22f * scale);
                if(Read(pose, BoneIndex(body, pose, "j_kao"), out var head, out _)) {
                    var face = Here(head);
                    limbs[count++] = new(top, face + (face - top) * .8f, .17f * scale, .17f * scale);
                }
            }
            grip = ArmPlacer.Outside(grip, outside, limbs[..count]);
        }
        return grip;
    }
}
