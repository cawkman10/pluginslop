using System;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;
using GameCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using GameObjectStruct = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;
using Skeleton = FFXIVClientStructs.FFXIV.Client.Graphics.Render.Skeleton;

namespace GrabbySlappy;

// The bones of a stand-in: where a model of our own (a toy, a phone, a leash, a liquid) has them. Used by name alone (Globals.cs).
internal static class StandInBones {
    // (the cum model, and which bones of the leash's skeleton its pieces are on: 128 blobs on j_leash_00..127, then 24 flat tubes of five
    // bones each on j_leash_128..247. The squirt's, the milk's and the drool's have their tubes behind their drops)
    internal const int ShotPerStandIn = 128;
    internal const int StrandTubes = 24;
    internal const int CumBones = ShotPerStandIn + StrandTubes * 5;

    /// <summary>The same as Pose, for what isn't drawn as a person: a minion, a stand-in, a loose model of ours.</summary>
    internal static unsafe hkaPose* MinionPose(nint actor, out Skeleton* skeleton, [System.Runtime.CompilerServices.CallerMemberName] string reader = "") {
        skeleton = null;
        if(!Presence.Has(actor, reader)) return null;
        var draw = ((GameCharacter*)actor)->GameObject.DrawObject;
        if(draw == null || draw->Object.GetObjectType() != ObjectType.CharacterBase) return null;
        skeleton = ((CharacterBase*)draw)->Skeleton;
        if(skeleton == null || skeleton->PartialSkeletons == null || skeleton->PartialSkeletonCount < 1) return null;
        var pose = skeleton->PartialSkeletons[0].GetHavokPose(0);
        if(pose == null || pose->Skeleton == null || pose->Skeleton->Bones.Length > 512) return null;
        return pose;
    }

    internal static unsafe int LeashBone(hkaPose* pose, string name) {
        var bones = pose->Skeleton->Bones;
        for(var i = 0; i < bones.Length; i++)
            if(string.Equals(bones[i].Name.String, name, StringComparison.Ordinal)) return i;
        return -1;
    }

    // (the stand-ins' j_leash_NN bones by number, looked up once per skeleton - by name every frame it was a string made
    // for every bone it went past, and the cum stand-ins have 64 of them)
    internal static unsafe int LeashBoneN(hkaPose* pose, int k) {
        var rig = Skeletons.Of(pose);
        if(rig.LeashBones is not { } index) {
            var bones = pose->Skeleton->Bones;
            index = new int[256];
            Array.Fill(index, -1);
            for(var i = 0; i < bones.Length; i++) {
                var name = bones[i].Name.String;
                if(name != null && name.Length is 10 or 11 && name.StartsWith("j_leash_", StringComparison.Ordinal) && int.TryParse(name.AsSpan(8), out var n) && n is >= 0 and < 256) index[n] = i;
            }
            rig.LeashBones = index;
        }
        return k is >= 0 and < 256 ? index[k] : -1;
    }

    /// <summary>A stand-in put where what it draws is, at this size (its culling: where it stands, its model times the
    /// size) - this frame's skeleton placed with it, so its bones are posed against where it is now.</summary>
    internal static unsafe void PlaceStandIn(nint obj, Skeleton* skeleton, Vector3 at, float size) {
        var o = (GameObjectStruct*)obj;
        o->Position = at;
        var draw = o->DrawObject;
        if(LooseModels.IsLooseBody(obj)) {
            if(draw == null || skeleton == null) return;
            LooseModels.PlaceModel((nint)draw, skeleton, at, size);
            LooseModels.LoosePosed((nint)draw);
            return;
        }
        if(draw != null) {
            draw->Object.Position = at;
            draw->Object.Scale = new Vector3(size);
        }
        if(skeleton != null) {
            skeleton->Transform.Position = at;
            skeleton->Transform.Scale = new Vector3(size);
        }
    }

    /// <summary>A bone put there in the world, that big (world sizes). False: that's nowhere, nothing's written.</summary>
    /// <param name="turn">In its model already.</param>
    internal static unsafe bool PutBone(in StandInFrame stand, hkQsTransformf* b, Vector3 world, Quaternion turn, Vector3 size) {
        var tr = Vector3.Transform(world - stand.At, stand.ToModel) / stand.Scale;
        var q = Quaternion.Normalize(turn);
        if(!float.IsFinite(tr.X + tr.Y + tr.Z + q.W)) return false;
        b->Translation.X = tr.X; b->Translation.Y = tr.Y; b->Translation.Z = tr.Z; b->Translation.W = 1;
        b->Rotation.X = q.X; b->Rotation.Y = q.Y; b->Rotation.Z = q.Z; b->Rotation.W = q.W;
        b->Scale.X = size.X / stand.Scale; b->Scale.Y = size.Y / stand.Scale; b->Scale.Z = size.Z / stand.Scale; b->Scale.W = 1;
        return true;
    }
}
