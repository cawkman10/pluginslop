using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Ape.Posing;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;
using PalmAxes = Ape.Posing.PalmFrame;   // (as in HandPoserFingers.cs)

namespace GrabbySlappy;

// (not in the SFW fork: nothing of it ever runs)
internal sealed class ToyPosing {
    internal float? Leaving(nint actor, int side) { return default; }
}
