using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;
using Ape;
using SolvedArm = Ape.ArmPose;

namespace PhoneSelfie;

/// <summary>Arms posed by APE.</summary>
internal sealed partial class Arms() {
    internal static readonly string[] TwistJoints = { "j_sebo_a", "j_sebo_b", "j_sebo_c" };
}
