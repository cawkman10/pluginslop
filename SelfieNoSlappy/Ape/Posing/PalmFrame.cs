using System.Numerics;
using static Ape.Posing.TwoBone;

namespace Ape.Posing;

/// <summary>
/// A palm in model space. The wrist is the origin and Length (wrist to middle knuckle, metres) the unit.
/// X runs to that knuckle, Y out of the palm and Z toward the index side on either hand, so one of the
/// two hands is a reflection of the other. All three are unit axes. A default frame has no length.
/// </summary>
public readonly record struct PalmFrame(Vector3 Wrist, Vector3 X, Vector3 Y, Vector3 Z, float Length)
{
    /// <summary>Measure from joints in model metres. Joints that give no palm return default.</summary>
    public static PalmFrame From(MotionSide side, Vector3 wrist, Vector3 middle, Vector3 index, Vector3 little)
    {
        var line = middle - wrist;
        var across = index - little;
        float length = line.Length();
        if (!(length is >= 1e-4f and < float.PositiveInfinity)) return default;
        var x = line / length;
        var y = Vector3.Cross(x, across);
        if (!(y.LengthSquared() is >= 1e-12f and < float.PositiveInfinity)) return default;
        y = Vector3.Normalize(y) * (side == MotionSide.Left ? 1 : -1);
        return new(wrist, x, y, Unit(across - x * Vector3.Dot(across, x) - y * Vector3.Dot(across, y), Vector3.Cross(x, y)), length);
    }

    /// <summary>Direction in palm axes, in model axes with its length kept.</summary>
    public Vector3 ModelDirection(Vector3 palm) => X * palm.X + Y * palm.Y + Z * palm.Z;
}
