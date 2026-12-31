using System;
using System.Numerics;

namespace GrabbySlappy;

/// <summary>To your seat, to a kart, round a pool table to your next shot: walked there by itself. Any key of yours takes over.</summary>
internal sealed class SeatWalk(Walker walker, Func<Vector3?> seat, Func<float> faces) {
    /// <summary>Every frame.</summary>
    internal void Tick() {
        walker.StartHook();
        if(!NoFollowHere && walker.IsOn && !Moment.GPosing && seat() is { } place) walker.SetOrder(new(place, faces(), WalkPace.Walk));
        else walker.SetOrder(new(null, float.NaN, WalkPace.Restore));
    }
}
