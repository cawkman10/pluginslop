using System;
using System.Numerics;
using GameObjectStruct = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace GrabbySlappy;

/// <summary>Somebody drawn off where they stand. Whether the game takes that offset as the world has it or turned with them: found out from where they're
/// drawn, while they stand still.</summary>
internal sealed class DrawOffset {
    private Vector3 written;
    private int mode, votes;             // (0 not known yet, 1 the world's, 2 turned with them)
    private float mapAngle, facing;
    private bool mapKnown;

    internal void Learn(Vector3 shown, float realStep) {
        var was = Horizontal(written);
        if(mode != 0 || realStep > .02f || was.Length() <= .1f || shown.Length() < was.Length() * .2f) return;
        var angle = WrapPi(MathF.Atan2(shown.X, shown.Z) - MathF.Atan2(was.X, was.Z));
        var vote = MathF.Abs(angle) < .35f ? 1 : MathF.Abs(WrapPi(angle - facing)) < .35f ? 2 : 0;
        mapAngle = mapKnown ? mapAngle + WrapPi(angle - mapAngle) * .3f : angle;
        mapKnown = true;
        if(vote != 0 && ++votes >= 3) mode = vote;
    }

    internal unsafe void Write(GameObjectStruct* obj, Vector3 wanted, float faces) {
        facing = faces;
        var turnBack = mode == 1 ? 0 : mode == 2 ? faces : mapAngle;
        written = Vector3.Transform(Horizontal(wanted), Quaternion.CreateFromAxisAngle(Vector3.UnitY, -turnBack)) with { Y = wanted.Y };
        obj->SetDrawOffset(written.X, written.Y, written.Z);
    }
}
