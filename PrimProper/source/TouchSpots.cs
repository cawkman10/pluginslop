using System;
using System.Collections.Generic;
using System.Numerics;

namespace GrabbySlappy;

/// <summary>Where a hand may go on somebody, and where it never does: not the bust, not the pelvis, on anybody. The original leaves the same parts out for
/// a Lalafell (LalaOff); here that goes for everyone, with the skin and the clothes round them.</summary>
internal static class TouchSpots {
    // (what hangs off the hips or the chest: the skin that follows it is theirs too. The thighs: the whole of them)
    private static readonly string[] Never = {
        "j_kosi", "j_asi_a", "j_sk_", "j_mune", "iv_c_mune", "iv_kyokin", "iv_shiri", "ya_shiri", "iv_daitai", "ya_daitai", "nf_", "iv_ochinko", "iv_funyachin", "iv_kintama",
        "iv_kougan", "iv_inshin", "iv_omanko", "iv_koumon", "iv_kuritto", "ya_fukubu", "iv_c_",
    };
    private static readonly string[] ArmBones = { "j_ude", "j_te_", "j_sako", "n_hkata", "n_hhiji", "n_hte", "j_hito", "j_naka", "j_kusu", "j_ko_", "j_oya", "iv_hito", "iv_naka", "iv_kusu", "iv_ko_", "iv_oya" };

    private static readonly int[] hands = [Array.FindIndex(ZoneDef.All, z => z.Kind == ZoneKind.Hand && z.Bone == "j_te_l"), Array.FindIndex(ZoneDef.All, z => z.Kind == ZoneKind.Hand && z.Bone == "j_te_r")];
    internal static int HandZone(int side) => hands[side];
    internal static bool NeverZone(ZoneKind kind) => LalaOff(kind);

    /// <summary>The bone a point follows most.</summary>
    internal static string MainBone(SkinCloud cloud, SkinVertex v) => Main(v) is var main && (uint)main < (uint)cloud.BoneNames.Count ? cloud.BoneNames[main] : string.Empty;
    /// <summary>(...into the skin's bones; -1: none.)</summary>
    internal static int Main(SkinVertex v) {
        var main = 0;
        for(var k = 1; k < v.Weights.Length && k < v.Bones.Length; k++) if(v.Weights[k] > v.Weights[main]) main = k;
        return v.Bones.Length > 0 ? v.Bones[main] : -1;
    }
    internal static bool ArmBone(string bone) => Starts(bone, ArmBones);

    private static bool Starts(string bone, string[] any) {
        foreach(var one in any) if(bone.StartsWith(one, StringComparison.Ordinal)) return true;
        return false;
    }

    /// <summary>That point of their skin, or of what's worn over it: the bust, the pelvis, the thighs, or right by them.</summary>
    internal static bool OffLimits(SkinCloud cloud, SkinVertex v) {
        if(LalaOff(v.Kind) || v.Area == TouchArea.Hips) return true;
        var bone = MainBone(cloud, v);
        if(bone.Length == 0) return true;
        if(v.Kind == ZoneKind.Tail) return !cloud.Rest.TryGetValue("n_sippo_a", out var root) || Vector3.Distance(v.Rest, root.At) < .09f * Tall(cloud);
        if(Starts(bone, Never)) return true;
        // (the arm itself. What hangs on the collarbone or the shoulder, or half on the chest, may be the front of a blouse: by where it is)
        if(OnlyArm(cloud, v)) return false;
        // (by where it is besides: a shirt's hem follows the spine, a long lock the head)
        return OffLimits(cloud, v.Rest);
    }

    private static bool OnlyArm(SkinCloud cloud, SkinVertex v) {
        for(var k = 0; k < v.Bones.Length && k < v.Weights.Length; k++) {
            if(!(v.Weights[k] > 0)) continue;
            var bone = (uint)v.Bones[k] < (uint)cloud.BoneNames.Count ? cloud.BoneNames[v.Bones[k]] : string.Empty;
            if(!Starts(bone, ArmBones) || bone.StartsWith("j_sako", StringComparison.Ordinal) || bone.StartsWith("n_hkata", StringComparison.Ordinal)) return false;
        }
        return true;
    }

    /// <summary>...a spot of the body at rest.</summary>
    internal static bool OffLimits(SkinCloud cloud, Vector3 at) {
        if(!cloud.Rest.TryGetValue("j_kosi", out var hips) || !cloud.Rest.TryGetValue("j_kubi", out var neck)) return true;   // (a body that isn't known)
        var span = Tall(cloud);
        if(cloud.Rest.TryGetValue("j_asi_b_l", out var knee) && at.Y < hips.At.Y + .08f * span && at.Y > knee.At.Y + .05f * span) return true;
        if(at.Y < hips.At.Y + .08f * span && at.Y > hips.At.Y - .25f * span) return true;
        foreach(var name in Breasts) {
            // (not known where: nowhere on the front of the chest or the belly)
            if(!cloud.Rest.TryGetValue(name, out var breast)) {
                if(at.Y < neck.At.Y - .01f * span && at.Y > hips.At.Y && at.Z > MathF.Min(hips.At.Z, neck.At.Z) - .01f * span && MathF.Abs(at.X) < .22f * span) return true;
                continue;
            }
            // (the front of the chest from over the bust to under it, and between: the collarbones, the ribs' sides and the back are free)
            var off = at - breast.At;
            if(off.Y < .085f * span && off.Y > -.15f * span && at.Z > breast.At.Z - .03f * span && MathF.Abs(at.X) < MathF.Abs(breast.At.X) + .115f * span) return true;
        }
        return false;
    }
    private static readonly string[] Breasts = { "j_mune_l", "j_mune_r" };

    /// <summary>How big a body it is: 1 for one whose hips and neck are 40 cm apart.</summary>
    private static float Tall(SkinCloud cloud) =>
        cloud.Rest.TryGetValue("j_kosi", out var hips) && cloud.Rest.TryGetValue("j_kubi", out var neck) ? Math.Clamp((neck.At.Y - hips.At.Y) / .40f, .3f, 2.5f) : 1;

    internal static bool ArmOf(SkinCloud cloud, SkinVertex v, int side) => cloud.Blocks.ArmOf(v, side);

    internal static readonly int LeftEar = Array.FindIndex(ZoneDef.All, z => z.Kind == ZoneKind.Ears), RightEar = Array.FindLastIndex(ZoneDef.All, z => z.Kind == ZoneKind.Ears);
    internal static readonly int Tail = Array.FindIndex(ZoneDef.All, z => z.Kind == ZoneKind.Tail);

    /// <summary>What a point's part is called on the wire: an ear and the tail their own, all else skin.</summary>
    internal static int ZoneOf(SkinVertex v) => v.Kind switch {
        ZoneKind.Tail => Tail,
        ZoneKind.Ears => v.PartBone.EndsWith("_r", StringComparison.Ordinal) ? RightEar : LeftEar,
        _ => ZoneDef.SkinZone,
    };

    /// <summary>The point of that skin nearest to a spot a pair told of (at rest). <paramref name="zone"/>: that part's.</summary>
    internal static int Nearest(SkinCloud cloud, Vector3 rest, int zone) {
        var kind = ZoneDef.All[zone].Kind;
        var (best, least) = (-1, float.MaxValue);
        foreach(ref readonly var block in cloud.Blocks.All.AsSpan()) {
            if(TouchBlocks.Off(rest, block.WireMiddle, block.WireHalf) > least) continue;
            foreach(var i in block.Points) {
                var v = cloud.Vertices[i];
                if(kind is ZoneKind.Ears or ZoneKind.Tail && v.Kind != kind || kind == ZoneKind.Hair && v.Area != TouchArea.Hair) continue;
                var far = Vector3.DistanceSquared(v.WireRest, rest);
                if(far < least || far == least && v.Index < best) (best, least) = (v.Index, far);
            }
        }
        return best;
    }

    /// <summary>Some point of an ear, for one that wasn't told where.</summary>
    internal static int Middle(SkinCloud cloud, int zone) {
        var kind = ZoneDef.All[zone].Kind;
        var (sum, count) = (Vector3.Zero, 0);
        foreach(var v in cloud.Vertices) if(Its(v)) { sum += v.WireRest; count++; }
        if(count == 0) return -1;
        var middle = sum / count;
        var (best, least) = (-1, float.MaxValue);
        foreach(var v in cloud.Vertices) if(Its(v) && Vector3.DistanceSquared(v.WireRest, middle) is var far && far < least) (best, least) = (v.Index, far);
        return best;
        bool Its(SkinVertex v) => v.Kind == kind && (kind != ZoneKind.Ears || ZoneOf(v) == zone) || kind == ZoneKind.Hair && v.Area == TouchArea.Hair;
    }
}
