using System;
using System.Numerics;
using FFXIVClientStructs.Havok.Animation.Rig;
using Ape;

namespace GrabbySlappy;

// The parts of a measured body as they are now: where each one is, how big, and which way it faces.
internal static unsafe partial class MeasuredBodies {

    /// <summary>A mouth as measured. A mouth's spot has no place of its own, only how far it's nudged off the middle of the lips:
    /// so on a measured face it's always theirs. Null: not measured, or the setting off.</summary>
    internal static MouthPlace? MeasuredMouth(nint actor) => MeasuredAsk(actor)?.Mouth;
}
