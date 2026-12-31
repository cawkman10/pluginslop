using System;
using System.Numerics;

namespace GrabbySlappy;

/// <summary>Two things asked all over: whether you're between two places, and where somebody's head is.</summary>
internal static class HereAndThere {
    internal static bool BetweenAreas => Moment.Between;

    /// <summary>Where someone's head is (world) - their feet and a bit, if it can't be found: not drawn just now, say. Null: they've gone, and nothing's heard
    /// of them (a sound with no place is played as if in your ears, however far off they were).</summary>
    internal static unsafe Vector3? HeadAt(nint actor) {
        var pose = Pose(actor, out _);
        if(pose != null && Root(actor, out var rootAt, out var rootTurn, out var rootScale)) {
            var head = BoneIndex(HandBody(actor), pose, "j_kao");
            if(head >= 0 && Read(pose, head, out var at, out _)) return rootAt + Vector3.Transform(at * rootScale, rootTurn);
            return rootAt + Vector3.UnitY * 1.5f * rootScale.Y;
        }
        return Presence.At(actor)?.Position is { } feet && float.IsFinite(feet.LengthSquared()) ? feet + Vector3.UnitY * 1.5f : null;
    }
}
