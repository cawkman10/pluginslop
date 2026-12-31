using System;
using System.Collections.Generic;
using System.Numerics;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace PhoneSelfie;

// A face's bones by name: which of them are the mouth's, the cheeks' and the rest's, which an expression shows on and which it leaves
// alone. Used by name alone (Globals.cs).
internal static class FaceBones {

    // (each face's head and eye bones, by its skeleton: looked for once - every name read each frame, for a crowd, is a lot)
    internal static unsafe (int Head, int Left, int Right) EyeBonesIn(hkaSkeleton* skeleton) {
        var rig = Skeletons.Of(skeleton);
        if(rig.EyeBones is { } known) return known;
        var found = (Head: -1, Left: -1, Right: -1);
        var bones = skeleton->Bones;
        for(var i = 0; i < bones.Length; i++)
            switch(bones[i].Name.String) { case "j_kao": found.Head = i; break; case "j_f_eye_l": found.Left = i; break; case "j_f_eye_r": found.Right = i; break; }
        rig.EyeBones = found;
        return found;
    }
}

internal sealed partial class Rig {
    internal (int Head, int Left, int Right)? EyeBones;
}
