using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;
using Ape;
using Ape.Posing;
using SolvedArm = Ape.ArmPose;
using ArmPath = Ape.ArmWay;

namespace GrabbySlappy;

// The rebuilt arm (ArmHold.cs) on everyone else's screen: the finished arm is told, nobody looks for it again.
//  - told is where the wrist is from a spot on the held one's skin and how the hand's turned there, both as that skin lies at
//    rest: it stays on it however their body moves here. And the elbow, the collarbone, the fingers. "No arm holds it" too;
//  - told anew only once it's visibly another: a breathing body sends nothing;
//  - here it's put on the bones as it is - no mesh, no surface, no landing: a crowd's arms cost next to nothing. The way there
//    and back is round their trunk;
//  - every number is checked, and what comes out has to be an arm: else theirs is left as animated.
internal sealed partial class Arms {
    /// <summary>An arm as it's told, rounded as it's sent. Never changed: another one is another arm.</summary>
    internal sealed class ToldArm() {
        public const int Count = 13 + 10;
    }

    /// <summary>Someone whose arms are told: their bones, and where each arm is.</summary>
    private sealed class ToldPerson {
    }

    private readonly Dictionary<nint, ToldPerson> toldPeople = ByAddress.Map<ToldPerson>();

    /// <summary>The way your upper body leans for a hand, for the "state" message.</summary>
    /// <param name="hands">Yours.</param>
    internal string ArmLeanState(HandSlots hands) =>
        armTrunk.To is var lean && lean != default && (hands[0] is { Releasing: false, Arm.Told: not null } || hands[1] is { Releasing: false, Arm.Told: not null })
            ? FormattableString.Invariant($",\"nl\":[{lean.Pitch:0},{lean.Yaw:0},{lean.Roll:0}]") : string.Empty;

    internal static TrunkLean ReadLean(JsonElement state) =>
        state.TryGetProperty("nl", out var a) && Vec(a, 0, 3) is { } v ? new(Math.Clamp(v.X, -20, 30), Math.Clamp(v.Y, -45, 45), Math.Clamp(v.Z, -15, 15)) : default;
}
