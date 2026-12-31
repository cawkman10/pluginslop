using System.Numerics;

namespace Ape.Posing;

/// <summary>
/// A limb of two bones bent so its end reaches a goal, for a program that turns the bones of a live pose itself and has no <see cref="PoseRig"/> for them.
/// Points and turns are in one space, whichever it is. A goal out of reach is come as near to as the limb goes. For an arm whose hand is given a turn as
/// well use <see cref="ArmPlacer"/>. Pure.
/// </summary>
public static class TwoBone
{

    /// <summary>The shortest turn from one way to another, of any length; none where either has no length.</summary>
    public static Quaternion Between(Vector3 from, Vector3 to)
    {
        if (!(from.LengthSquared() > 1e-10f) || !(to.LengthSquared() > 1e-10f))
            return Quaternion.Identity;
        (from, to) = (Vector3.Normalize(from), Vector3.Normalize(to));
        var dot = Vector3.Dot(from, to);
        if (dot > -.99999f)
            return Quaternion.Normalize(new Quaternion(Vector3.Cross(from, to), 1 + dot));
        var axis = Vector3.Cross(from, Vector3.UnitX);
        return Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis.LengthSquared() < 1e-6f ? Vector3.Cross(from, Vector3.UnitY) : axis), MathF.PI);
    }

    internal static float Cosine(float a, float b, float far) =>
        Math.Clamp((a * a + far * far - b * b) / (2 * a * far), -1, 1);

    internal static Vector3 Unit(Vector3 v, Vector3 otherwise) => v.LengthSquared() > 1e-10f ? Vector3.Normalize(v) : otherwise;
}
