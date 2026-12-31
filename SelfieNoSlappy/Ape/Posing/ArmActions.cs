using System.Numerics;
using static Ape.Posing.TwoBone;

namespace Ape.Posing;

public static partial class ArmPlacer
{
    private static bool ValidArm(in ArmTurns arm) =>
        ValidTurn(arm.Chest) && ValidTurn(arm.Upper) && ValidTurn(arm.Fore) && ValidTurn(arm.Hand) &&
        float.IsFinite(arm.Shoulder.LengthSquared() + arm.Elbow.LengthSquared() + arm.Wrist.LengthSquared()) &&
        Vector3.DistanceSquared(arm.Shoulder, arm.Elbow) > Tiny * Tiny && Vector3.DistanceSquared(arm.Elbow, arm.Wrist) > Tiny * Tiny;
}
