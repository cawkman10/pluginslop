using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FFXIVClientStructs.Havok.Animation.Rig;

namespace GrabbySlappy;

// Prefer Eve's nf_bulge_a (hips to navel), then the YAS belly bones. Their own physics is already in the pose.
// When neither follows what's worn, Jiggle.cs widens the lower spine.
internal sealed partial class Jiggles {
    private const string BulgeBoneName = "nf_bulge_a";

    /// <summary>Choose one set of weighted bones while reading the outfit, before the skin points are thinned.</summary>
    internal static string[]? BulgeBonesWorn(SkinCloud cloud, SkinCandidates found, out string why) {
        why = "nothing worn follows it";
        var nf = new HashSet<int>();
        var yas = new HashSet<int>();
        var rue = ZoneDef.RueBelly;
        for(var i = 0; i < cloud.BoneNames.Count; i++) {
            var name = cloud.BoneNames[i];
            if(name.EndsWith(BulgeBoneName, StringComparison.Ordinal)) nf.Add(i);
            else if(name == rue.Bone || Array.IndexOf(rue.Carry, name) >= 0) yas.Add(i);
        }
        if(nf.Count > 0 && cloud.Rest.ContainsKey(BulgeBoneName) && FollowsBelly(found, nf, 0.1f, out why)) return [BulgeBoneName];
        // Rue+ Yiggle's chest and legs peak at just 24/255 and 25/255 even with the YAS weights added together.
        if(yas.Count > 0 && FollowsBelly(found, yas, 0.05f, out why)) return yas.Select(i => cloud.BoneNames[i]).ToArray();
        return null;
    }

    /// <summary>(As the skin's read) whether the belly can bulge by its bone: the body or legs worn follow it - their skin,
    /// or a suit in its place - and so does what's right on them: clothes that don't, it would come out through; skin next
    /// to it that doesn't (the other half of the body), it would tear off at the waist.</summary>
    private static bool FollowsBelly(SkinCandidates found, HashSet<int> slots, float follows, out string why) {
        const float cube = 0.025f, bare = 0.02f;
        // (by cube: the most each piece there follows it, and whether it's skin)
        var pieces = new Dictionary<long, Dictionary<int, (float Most, bool Skin)>>();
        foreach(var byFile in found.Groups.Values)
            foreach(var list in byFile.Values)
                foreach(ref readonly var v in list.Span) {
                    var on = 0f;
                    for(var k = v.First; k < v.First + v.Count; k++) if(slots.Contains(found.Bones[k])) on += found.Weights[k];
                    var key = CubeKey(v.Rest, cube);
                    if(!pieces.TryGetValue(key, out var there)) pieces[key] = there = new();
                    there[v.Model] = (there.TryGetValue(v.Model, out var had) ? MathF.Max(had.Most, on) : on, v.OwnSkin);
                }
        int spots = 0, covered = 0, torn = 0;
        foreach(var there in pieces.Values) {
            bool follow = false, skinFollows = false, stiffClothes = false, stiffSkin = false;
            foreach(var (most, own) in there.Values) {
                if(most >= follows) { follow = true; skinFollows |= own; }
                if(most < bare) { if(own) stiffSkin = true; else stiffClothes = true; }
            }
            if(!follow) continue;
            spots++;
            if(stiffClothes) covered++;
            if(stiffSkin && skinFollows) torn++;
        }
        why = $"{spots} spots follow it, {covered} of them by clothes that don't, {torn} by skin that doesn't";
        return spots >= 8 && covered * 4 < spots && torn < 3;
    }
}
