using System.Collections.Generic;
using System.Numerics;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace GrabbySlappy;

/// <summary>One character's hands while they're posed (ApplyHandSet): whose, on which pose, and what the body was made ready with. There's
/// one for all real hands, as a set is through before the next begins, and one for the ghost. Everything in it is given anew for each.</summary>
internal sealed unsafe class HandSet {
    public bool Cheap;   // (yours - a pair's some way off, without the fine work - the ghost's)
    public PoseView Pose;
    public Body Body = null!;
    public BoneSet Touched = null!;                      // (the bones posed)
}

/// <summary>A shaft, an ear, a tail or a lock of hair as the hand round it takes it, in the hand's owner's model space.</summary>
/// <param name="Radius">Its thickness at <paramref name="At"/>.</param>
internal readonly record struct Tube(Vector3 At, Vector3 Dir, float Radius) {
    /// <summary>A measured shaft (MeasuredShaftAt): how much thicker it gets toward its tip, m a metre, and how much thinner and thicker than
    /// Radius it is anywhere: the taper goes no further.</summary>
    public float Slope { get; init; }
    public float Below { get; init; }
    public float Above { get; init; }

    // The fingers can reach past the measured rings. The taper stops there, the surface goes on.
    public Ape.Posing.AxialSurface Surface => new(At, Dir, Radius, Slope, Below, Above, float.NegativeInfinity, float.PositiveInfinity) { MinimumRadius = 0.002f };
}

/// <summary>One hand of a set on its way onto what it holds: what one part of the work finds out and a later one needs. All in its owner's
/// model space. Emptied before each hand, but for the skin round it.</summary>
internal sealed unsafe class HandSolve(HandSet set) {

    public readonly HandSet Set = set;
    public readonly Contact Contact = new();   // (the skin round this hand)
    public HandHold Hold = null!;
    public int Side;            // (Nth: 0 the hand posed first, 1 the second)
    public Matrix4x4 HandDelta;
    public bool Settled, Rests;      // (lying still on its skin - and that skin not read this frame: its seat and fingers go on to where they were last found to)

    // round a shaft or a loose part
    public bool Grip;
    public Tube? Tube;               // (what the fingers close round, null: nothing like that)

    // the fingers
    public float FingerThick;        // (from their bones to their skin, where that isn't known)
}
