using System.Collections.Generic;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace PhoneSelfie;

// The bones of your own head while it's hidden in first person (PovHead.cs hides it): how each was before, and as it was left.
// Whoever reads or measures a bone asks here, so that the head counts at its own size and place. The two questions are used by name alone.
internal static unsafe class HiddenHead {
    private static readonly Dictionary<(nint Pose, int Bone), (hkQsTransformf Base, hkQsTransformf Result)> povWritten = new();

    /// <summary>(The bone update) this bone's one of your hidden head's: shrunk at the end of the last frame - or of this one, from
    /// PovHead.Apply on. What's been measured on it as drawn has that in it.</summary>
    internal static bool PovHidden(hkaPose* pose, int index) => OnBoneThread && Has(pose, index);
    internal static bool Has(hkaPose* pose, int index) => povWritten.ContainsKey(((nint)pose, index));
}
