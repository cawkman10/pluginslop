using System.Collections.Generic;
using FFXIVClientStructs.Havok.Animation.Rig;

namespace GrabbySlappy;

/// <summary>The bones a set of hands takes up and leaves: put back as the game had them before it's posed, noted after.</summary>
internal sealed unsafe class HandSetBones() {

    /// <summary>Where an arm's posed from: the collarbone (it's turned toward a far reach), else the upper arm.</summary>
    internal static int ArmTop(Body body, PoseView pose, int side, int upper) {
        var collar = BoneIndex(body, pose, side == 0 ? "j_sako_l" : "j_sako_r");
        return collar >= 0 ? collar : upper;
    }
}
