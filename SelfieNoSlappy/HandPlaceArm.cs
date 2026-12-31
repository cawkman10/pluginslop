using System;
using System.Collections.Generic;
using System.Numerics;
using Ape.Posing;
using FFXIVClientStructs.Havok.Animation.Rig;

namespace PhoneSelfie;

/// <summary>A hand moved by its handle - a sign's, a toy's: the hand goes just where it's put and turned just as it's turned; the
/// elbow, the collarbone and the upper body follow the guide.</summary>
internal sealed class PlacedHands() {

    // (the table's arm is the left one: a way in the chest's frame to it and back, the right mirrored)
    internal static Vector3 OwnSide(Vector3 v, float outward) => outward > 0 ? v : MotionMirror.Position(v);
}
