using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Ape.Posing;
using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;
using GameCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace GrabbySlappy;

internal static unsafe partial class Skeletons {
    /// <summary>The bones of the character's other skeletons (face, hair, tail...) that the body's doesn't have, with
    /// their rest transforms (model space): each from the nearest bone above it the body's skeleton does have.</summary>
    internal static unsafe void AddOtherSkeletons(nint actor, Dictionary<string, (Vector3 At, Quaternion Turn, Vector3 Scale)> rest, Dictionary<string, string> parentsOut) {
        var draw = ((GameCharacter*)actor)->GameObject.DrawObject;
        if(draw == null || draw->Object.GetObjectType() != ObjectType.CharacterBase) return;
        var characterBase = (CharacterBase*)draw;
        if(characterBase->GetModelType() != CharacterBase.ModelType.Human) return;
        var skeleton = characterBase->Skeleton;
        if(skeleton == null || skeleton->PartialSkeletons == null) return;
        var known = new Dictionary<string, (Vector3 At, Quaternion Turn, Vector3 Scale)>(rest);   // (the body's)
        var chain = new List<int>();
        for(var p = 1; p < skeleton->PartialSkeletonCount; p++) {
            var partial = skeleton->PartialSkeletons[p].GetHavokPose(0);
            if(partial == null || partial->Skeleton == null) continue;
            if(partial->Skeleton->Bones.Length > 4096) continue;
            var bones = Skeletons.Of(partial).Rest;
            for(var i = 0; i < bones.Length; i++) {
                var name = bones[i].Name;
                if(name.Length == 0 || rest.ContainsKey(name)) continue;
                if(bones[i].Parent >= 0) parentsOut[name] = bones[bones[i].Parent].Name;
                // up to a bone the body has (or this skeleton's root), then down again by the rest pose
                chain.Clear();
                (Vector3 At, Quaternion Turn, Vector3 Scale) from = (Vector3.Zero, Quaternion.Identity, Vector3.One);
                for(var b = i; b >= 0; b = bones[b].Parent) {
                    if(b != i && known.TryGetValue(bones[b].Name, out var anchor)) { from = anchor; break; }
                    chain.Add(b);
                }
                var (at, turn, scale) = from;
                for(var k = chain.Count - 1; k >= 0; k--) {
                    var local = bones[chain[k]].Local;
                    at += Vector3.Transform(local.At * scale, turn);
                    turn = Quaternion.Normalize(turn * local.Turn);
                    scale *= local.Scale;
                }
                rest[name] = (at, turn, scale);
            }
        }
    }

    /// <summary>Which skeletons the character has now (0: none) - a redraw, new hair, changes it.</summary>
    internal static unsafe long SkeletonsPrint(nint actor) {
        if(!Presence.Has(actor)) return 0;
        var draw = ((GameCharacter*)actor)->GameObject.DrawObject;
        if(draw == null || draw->Object.GetObjectType() != ObjectType.CharacterBase) return 0;
        var characterBase = (CharacterBase*)draw;
        if(characterBase->GetModelType() != CharacterBase.ModelType.Human) return 0;
        var skeleton = characterBase->Skeleton;
        if(skeleton == null || skeleton->PartialSkeletons == null) return 0;
        var print = new HashCode();
        for(var p = 0; p < skeleton->PartialSkeletonCount; p++) {
            var partial = skeleton->PartialSkeletons[p].GetHavokPose(0);
            print.Add((nint)partial);
            if(partial != null && partial->Skeleton != null) print.Add(Skeletons.Of(partial));
        }
        return ((long)print.ToHashCode() << 1) | 1;
    }
}

// Ears, tails and hair: their bones aren't in the body's own skeleton but in the extra ones the game attaches (the face's
// skeleton holds the ears, the tail its own, the hair its own) - so they're looked up in all of them. Pulled, the chain
// bends toward the pull, shared along its links (the tip turns the most), and everything hanging off it goes along.
internal sealed class LooseChains() {

    // Each link of a tail / ear swings on its own: it has weight (it keeps going the way it went), a joint spring that
    // pulls it toward its share of the bend (stiff at the base, loose toward the tip), and drag. A link's spring pushes
    // its parent back the other way, so a swing at the base runs down the tail as a wave and the tip whips after it.
    private sealed class LooseSim {
        public nint Pose;
        public readonly List<int> Under = new();
    }
    private readonly Dictionary<(nint Actor, string Zone), LooseSim> looseSims = ByAddress.Map<(nint Actor, string Zone), LooseSim>(k => k.Actor);

    internal (nint Pose, List<int>? Under) PulledHair(nint actor) =>
        looseSims.TryGetValue((actor, ZoneDef.All[HairZone].Name), out var pulled) ? (pulled.Pose, pulled.Under) : default;

    // ---- hair: which bones it has depends on the hair model (custom ones bring their own skeleton), so each character's
    // locks are found as it's drawn, and one lock at a time is pulled - the one taken nearest the mouse / the hand

    /// <summary>A lock of hair: its bones, base to tip, in the skeleton that holds them. Known by its tip bone (where locks
    /// branch they share their first bones; the tip is each one's own).</summary>
    internal sealed class HairChain {
    }
    private sealed record HairSet(long Print, SkinCloud? Skin, List<HairChain> Chains);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<nint, HairSet> hairSets = ByAddress.Shared<HairSet>();       // (asked from the bone update too)
    internal static int HairZone { get; } = Array.FindIndex(ZoneDef.All, z => z.Kind == ZoneKind.Hair);
    internal void ForgetHairSet(nint actor) => hairSets.TryRemove(actor, out _);

    internal static bool HairBone(string name) => name.StartsWith("j_kami", StringComparison.Ordinal) || name.StartsWith("j_ex_h", StringComparison.Ordinal);
}
