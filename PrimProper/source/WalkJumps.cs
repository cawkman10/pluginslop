using System;
using System.Numerics;
using CharacterStruct = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace GrabbySlappy;

internal sealed partial class Walker {
    private DateTime lastSteeredAt, lastJumpAt;
    private bool softJump;   // jumping to get up something (StuckJump): walking pace till landed
    private DateTime? softJumpAt;   // (slowed down to a walk first - then the jump)

    private Vector3 stuckFrom;
    private DateTime stuckSince;

    /// <summary>Walked somewhere, and not getting anywhere: a ledge, a fence. Jumped over.</summary>
    internal void StuckJump(Vector3 me) {
        var now = DateTime.UtcNow;
        if((now - lastSteeredAt).TotalSeconds > .2 || Horizontal(me - stuckFrom).Length() > .25f) { (stuckFrom, stuckSince) = (me, now); return; }
        if((now - stuckSince).TotalSeconds < .5 || (now - lastJumpAt).TotalSeconds < 1.2) return;
        stuckSince = now;
        Jump();
    }

    /// <summary>The game's own jump, as your key does it.</summary>
    internal unsafe void Jump() {
        if(SelfActor() is not { } me || ((CharacterStruct*)me.Address)->IsJumping() || (DateTime.UtcNow - lastJumpAt).TotalSeconds < .6) return;
        lastJumpAt = DateTime.UtcNow;
        FFXIVClientStructs.FFXIV.Client.Game.ActionManager.Instance()->UseAction(FFXIVClientStructs.FFXIV.Client.Game.ActionType.GeneralAction, 2);
    }

    /// <summary>The ground height under a spot (the game's collision, straight down from above) - null: none near (a hole / a drop).</summary>
    internal static unsafe float? GroundAt(Vector3 spot, float around) {
        var origin = new Vector3(spot.X, around + 3, spot.Z);
        if(!FFXIVClientStructs.FFXIV.Common.Component.BGCollision.BGCollisionModule.RaycastMaterialFilter(origin, new Vector3(0, -1, 0), out var hit, 8)) return null;
        return hit.Point.Y;
    }
}
