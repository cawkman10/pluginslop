using System.Numerics;

namespace Ape.Posing;

/// <summary>Measured in model metres. Along goes all the way from wrist to middle knuckle.</summary>
public readonly record struct PalmRest(Vector3 Centre, Vector3 Normal, Vector3 Along)
{
    /// <summary>Use the middle knuckle itself for contact there. A missing palm returns default.</summary>
    public static PalmRest From(MotionSide side, Vector3 wrist, Vector3 middle, Vector3 index, Vector3 little, bool knuckle = false)
    {
        var fingers = middle - wrist;
        var n = Vector3.Cross(fingers, index - little);
        if (!(n.LengthSquared() is >= 1e-10f and < float.PositiveInfinity)) return default;
        return new(knuckle ? middle : Vector3.Lerp(wrist, middle, .6f),
            Vector3.Normalize(n) * (side == MotionSide.Left ? 1 : -1), fingers);
    }
}
