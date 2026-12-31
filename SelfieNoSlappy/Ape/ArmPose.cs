using System.Numerics;

namespace Ape;

/// <summary>What an arm's joints are counted from: its rest, in body space, and the hand's under the forearm. Outward is minus X on the right arm.</summary>
readonly record struct ArmZero(float Out, Vector3 UpperWay, Vector3 Hinge, Quaternion HandRest);

/// <summary>One complete arm: what is tested is what is written.</summary>
public readonly partial struct ArmPose {

    /// <summary>The way an elbow points by itself, for a wrist that far off the shoulder in arm lengths: both (out, up, front).</summary>
    internal static Vector3 NaturalElbow(Vector3 v) => new(.497f - .618f * v.X + .315f * v.Y + .247f * v.Z,
        -.284f - .109f * v.X - .269f * v.Y - .665f * v.Z, .117f - .934f * v.X + .848f * v.Y - .126f * v.Z);

    internal static Quaternion Shortest(Vector3 from, Vector3 to) {
        var q = new Quaternion(Vector3.Cross(from, to), 1 + Vector3.Dot(from, to));
        return q.LengthSquared() < 1e-9f ? Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI) : Quaternion.Normalize(q);
    }

    internal static ArmAngles Read(in ArmZero rig, Quaternion upper, Quaternion fore, Quaternion hand) {
        var x = Vector3.Transform(Vector3.UnitX, upper);
        var hinge = Vector3.Transform(Vector3.UnitZ, upper);
        var natural = Vector3.Transform(rig.Hinge, Shortest(rig.UpperWay, x));
        float roll = MathF.Atan2(Vector3.Dot(hinge, Vector3.Cross(x, natural)), Vector3.Dot(hinge, natural)) * rig.Out;
        var turn = Quaternion.Inverse(upper) * fore;
        if (turn.W < 0) turn = -turn;
        float bend = -2 * MathF.Atan2(turn.Z, turn.W);
        float aside = 2 * MathF.Asin(MathF.Min(1, MathF.Sqrt(turn.X * turn.X + turn.Y * turn.Y)));
        var wrist = Wrist(rig.HandRest, fore, hand);
        const float d = 1 / ArmRig.Degree;
        return new(MathF.Asin(Math.Clamp(x.Y, -1, 1)) * d, MathF.Atan2(x.Z, x.X * rig.Out) * d, roll * d, bend * d, aside * d,
            -wrist.X * rig.Out * d, -wrist.Y * rig.Out * d, wrist.Z * d);
    }

    internal static Vector3 Wrist(Quaternion rest, Quaternion fore, Quaternion hand) {
        var off = Quaternion.Inverse(rest) * Quaternion.Inverse(fore) * hand;
        if (off.W < 0) off = -off;
        float twist = 2 * MathF.Atan2(off.X, off.W);
        var bent = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -twist) * off;
        if (bent.W < 0) bent = -bent;
        float sin = MathF.Sqrt(bent.Y * bent.Y + bent.Z * bent.Z);
        float scale = sin > 1e-6f ? 2 * MathF.Atan2(sin, bent.W) / sin : 2;
        return new(twist, bent.Y * scale, bent.Z * scale);
    }

    internal static Quaternion Jointed(Quaternion rest, Quaternion fore, Vector3 wrist) {
        var bend = wrist with { X = 0 };
        float angle = bend.Length();
        var off = Quaternion.CreateFromAxisAngle(Vector3.UnitX, wrist.X);
        if (angle > 1e-6f) off *= Quaternion.CreateFromAxisAngle(bend / angle, angle);
        return Quaternion.Normalize(fore * rest * off);
    }

    internal static float UpperRoll(float side, Quaternion rest, Quaternion collar, Quaternion upper) {
        const float middle = -35 * ArmRig.Degree;
        var off = Quaternion.Inverse(rest) * Quaternion.Inverse(collar) * upper;
        return (middle + MathF.IEEERemainder(2 * MathF.Atan2(off.X, off.W) * side - middle, MathF.Tau)) * side;
    }
}
