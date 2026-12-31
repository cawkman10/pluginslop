using System.Numerics;
using static Ape.Posing.TwoBone;

namespace Ape.Posing;

/// <summary>An arm in a common frame without a rig. Forearm and hand point along local Z, palm along Y. Bend is relative to the forearm.</summary>
public readonly record struct ArmSample(Vector3 Upper, Quaternion Forearm, Quaternion Bend)
{

    internal static Quaternion Frame(Vector3 along, Vector3 up)
    {
        var z = Unit(along, Vector3.UnitY);
        var y = up - z * Vector3.Dot(up, z);
        if (y.LengthSquared() < 1e-8f) y = Vector3.Cross(z, MathF.Abs(z.X) < .999f ? Vector3.UnitX : Vector3.UnitY);
        y = Vector3.Normalize(y);
        return ArmRig.Axes(Vector3.Cross(y, z), y, z);
    }
}
