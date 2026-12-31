using System.Numerics;

namespace Ape.Posing;

public static partial class ArmPlacer
{

    // A hand that gives its wrist has no palm to weigh: it stays at the end it was at until the other side can have the roll itself.
    private static int KeptSide(ArmBones arm, in ArmTurns pose, int kept)
    {
        float roll = ArmPose.Wrist(arm.Zero.HandRest, pose.Fore, pose.Hand).X;
        if (!(MathF.Abs(roll) > RoundBack * ArmRig.Degree))
            return 0;
        return kept != 0 && MathF.Abs(roll) > MostRoll ? kept : roll < 0 ? -1 : 1;
    }

    // Swinging the elbow or correcting the palm turns the forearm a little, which must not take the hand over to the other end.
    private static float HeldRoll(float roll, int end) => MathF.Abs(roll) > RoundBack * ArmRig.Degree && roll * end < 0
        ? end * MostRoll : Math.Clamp(roll, -MostRoll, MostRoll);

    /// <summary>The arm with its hand rolled only as far as it goes on that side. Its bend stays as asked.</summary>
    private static ArmTurns Held(ArmBones arm, in ArmTurns bent, int end)
    {
        var wrist = ArmPose.Wrist(arm.Zero.HandRest, bent.Fore, bent.Hand);
        float roll = HeldRoll(wrist.X, end);
        return roll == wrist.X ? bent : bent with { Hand = ArmPose.Jointed(arm.Zero.HandRest, bent.Fore, wrist with { X = roll }) };
    }
}
