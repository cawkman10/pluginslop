using System.Numerics;

namespace Ape.Posing;

/// <summary>A hinge in the starting model pose. Low and High limit its turn in radians, Share is radians per unit of curl.</summary>
public readonly record struct FingerConstraint(int Joint, Vector3 Axis, float Low, float High, float Share);

public static partial class HandShapes
{

    /// <summary>
    /// Replay the eased curl as two model-space branch turns. The second axis follows the first turn.
    /// Set <paramref name="openingShare"/> to 1 for the endpoint search. Returns two moves or zero on failure.
    /// </summary>
    public static int CurlMoves(ReadOnlySpan<FingerConstraint> constraints, float curl, Span<ReachMove> moves, float openingShare = .25f)
    {
        if (moves.Length < 2 || !ValidHinges(constraints) || !float.IsFinite(curl + openingShare)) return 0;
        var (a, b) = CurlTurns(constraints[0], constraints[1], curl, openingShare);
        if (!ReachMath.Valid(a) || !ReachMath.Valid(b)) return 0;
        moves[0] = new(constraints[0].Joint, default, a);
        moves[1] = new(constraints[1].Joint, default, b);
        return 2;
    }

    private static bool ValidHinges(ReadOnlySpan<FingerConstraint> hinges)
    {
        static bool Valid(FingerConstraint hinge) => hinge.Joint >= 0 && hinge.Axis.LengthSquared() is > 1e-10f and < float.PositiveInfinity &&
            hinge.Low <= hinge.High && float.IsFinite(hinge.Share);
        return hinges.Length == 2 && hinges[0].Joint != hinges[1].Joint && Valid(hinges[0]) && Valid(hinges[1]);
    }

    private static (Quaternion Base, Quaternion Tip) CurlTurns(FingerConstraint first, FingerConstraint second, float curl, float openingShare)
    {
        var a = Quaternion.CreateFromAxisAngle(Vector3.Normalize(first.Axis), Math.Clamp(curl * first.Share, first.Low, first.High));
        var axis = Vector3.Normalize(Vector3.Transform(second.Axis, a));
        float tip = curl < 0 ? curl * openingShare : curl;
        return (a, Quaternion.CreateFromAxisAngle(axis, Math.Clamp(tip * second.Share, second.Low, second.High)));
    }
}
