using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Ape;
using Ape.Posing;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace GrabbySlappy;

/// <summary>Fits carry hand contacts to skin and applies carrier, carried, and dangling limb poses each frame.</summary>
internal sealed class CarryPoser() {

    internal const float CarryLooseWithin = 18f;   // (metres from the camera)
}
