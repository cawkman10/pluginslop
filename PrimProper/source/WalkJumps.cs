using System;
using System.Numerics;
using CharacterStruct = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace GrabbySlappy;

internal sealed partial class Walker {
    private DateTime lastSteeredAt, lastJumpAt;
    private bool softJump;   // jumping to get up something (StuckJump): walking pace till landed
    private DateTime? softJumpAt;   // (slowed down to a walk first - then the jump)

    /// <summary>The ground height under a spot (the game's collision, straight down from above) - null: none near (a hole / a drop).</summary>
    internal static unsafe float? GroundAt(Vector3 spot, float around) {
        var origin = new Vector3(spot.X, around + 3, spot.Z);
        if(!FFXIVClientStructs.FFXIV.Common.Component.BGCollision.BGCollisionModule.RaycastMaterialFilter(origin, new Vector3(0, -1, 0), out var hit, 8)) return null;
        return hit.Point.Y;
    }
}
