using System.Numerics;

namespace GrabbySlappy;

internal static class FloorRay {
    /// <summary>The ground under a spot: the game's collision, straight down from a little above <paramref name="near"/> (a stair or two up). Null: none.</summary>
    internal static unsafe float? Under(Vector3 spot, float near) {
        var origin = new Vector3(spot.X, near + 1.6f, spot.Z);
        if(!FFXIVClientStructs.FFXIV.Common.Component.BGCollision.BGCollisionModule.RaycastMaterialFilter(origin, new Vector3(0, -1, 0), out var hit, 6f)) return null;
        return float.IsFinite(hit.Point.Y) ? hit.Point.Y : null;
    }
}
