using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Threading;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;
using Ape;
using SolvedArm = Ape.ArmPose;

namespace GrabbySlappy;

internal sealed unsafe partial class HandPoser : Arms.IGraspAim {
}

// A hand DPS held by the shape of what it holds (APE's ArmGrasp, its docs/arm.md "Round a shaft, into an opening"): a
// stroking hand round the measured shaft, fingers into the measured opening - the whole arm worked
// out, out of both bodies. Behind Measured spots.
//  - the shaft's place along it and the fingering's depth come from the stroke as before; the hand goes along with its choices;
//  - a stroking hand's grip is chosen for its whole stroke. Either hand goes plain for the rest of the hold if the
//    grip is refused, lost for too long or what it needs isn't measured in time;
//  - the shaft stands for itself as a tube: its own mesh is left out of the questions (BodyData.Shaft);
//  - the pairs are told the choices (GraspTold), and make the hand again on their own measure of the shaft or the opening.
internal sealed partial class Arms {
    // Choosing the turn advances it. Leave the starting turn alone until there's a measured shaft.
    internal interface IGraspAim {
    }

    /// <summary>One hand of yours held this way.</summary>
    private sealed class GraspHand() {
    }

    private readonly GraspHand?[] graspHands = new GraspHand?[2];

    internal void DropGrasps() {
        Array.Clear(graspHands);
        toldPeople.Clear();
    }

    private bool ArmBodyFresh(nint who, ArmBody made) => Skin(who) is { } cloud && cloud.Surface == made.Mesh;
}
