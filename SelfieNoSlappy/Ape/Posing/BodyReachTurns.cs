using System.Numerics;

namespace Ape.Posing;

public static partial class BodyReach
{
    // The spine can turn without a head, either shoulder or legs.
    private static bool HasBack(in ReachFrame frame, int count)
    {
        if (!frame.Posed) return false;
        foreach (int bone in frame.Rig.Back[..count])
            if (bone < 0 || !ReachMath.Valid(frame.Model[bone])) return false;
        return true;
    }

    /// <summary>Distribute signed yaw, pitch and roll (XYZ in radians) in a model heading's axes, from the waist up.</summary>
    public static int TurnBack(in ReachFrame frame, Quaternion heading, Vector3 angles, ReadOnlySpan<float> shares, Span<ReachMove> moves)
    {
        if (shares.Length is < 1 or > BackMoves || moves.Length < shares.Length || !HasBack(frame, shares.Length) ||
            !ReachMath.Valid(heading) || !float.IsFinite(angles.LengthSquared())) return 0;
        Span<ReachMove> next = stackalloc ReachMove[BackMoves];
        var inverse = Quaternion.Inverse(heading);
        for (int i = 0; i < shares.Length; i++)
        {
            var part = angles * shares[i];
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, part.X) *
                Quaternion.CreateFromAxisAngle(Vector3.UnitX, part.Y) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, part.Z);
            turn = Quaternion.Normalize(heading * turn * inverse);
            if (!ReachMath.Valid(turn)) return 0;
            next[i] = new(frame.Rig.Back[i], default, turn);
        }
        next[..shares.Length].CopyTo(moves);
        return shares.Length;
    }
}
