using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Ape;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace GrabbySlappy;

internal static unsafe partial class MeasuredBodies {
    /// <summary>What cum lands on, of what a surface has: the same as CumSticksTo and Slappy's reading of the skin have it - no
    /// hand, shaft, balls, hair, ear or tail, nothing in the mouth, no jewellery and no fur.</summary>
    internal static bool ShotTakes(BodyMeasures body, HitPart part) {
        if(part.Cover is Cover.Hair or Cover.Lashes or Cover.Eyes or Cover.Mouth or Cover.Accessory or Cover.Fur) return false;
        if(part.Area is BodyArea.Hand or BodyArea.Ear or BodyArea.Tail or BodyArea.Hair) return false;
        // (a piece's own copy of one too: nf_iv_kintama...)
        if(part.Bone < 0 || part.Bone >= body.Bones.Length) return true;   // (skin no bone holds: nothing says it's one of those)
        var bone = body.Bones[part.Bone].Name;
        return !Array.Exists(ShotPassesBones, b => bone.Contains(b, StringComparison.Ordinal));
    }
    private static readonly string[] ShotPassesBones = { "iv_ochinko", "iv_funyachin", "iv_kintama", "iv_tama", "iv_kougan" };
}
