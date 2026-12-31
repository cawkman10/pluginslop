using System.Numerics;

namespace Ape.Posing;

public static partial class ArmPlacer
{
    /// <summary>
    /// Push a point out of each capsule in order. Supply a unit direction for a point right on the line.
    /// </summary>
    public static Vector3 Outside(Vector3 point, Vector3 fallback, ReadOnlySpan<Sweep> obstacles)
    {
        foreach (ref readonly var obstacle in obstacles)
        {
            var line = obstacle.B - obstacle.A;
            var length2 = line.LengthSquared();
            var t = length2 > 1e-6f ? Vector3.Dot(point - obstacle.A, line) / length2 : 0;
            var change = obstacle.RadiusB - obstacle.RadiusA;
            if (change != 0)
            {
                // On a taper the nearest surface is a little farther toward the thick end.
                t = length2 <= change * change ? (change > 0 ? 1 : 0)
                    : t + (point - obstacle.A - line * t).Length() * change / MathF.Sqrt(length2 * (length2 - change * change));
            }
            t = Math.Clamp(t, 0, 1);
            var centre = obstacle.A + line * t;
            var away = point - centre;
            var far = away.Length();
            var radius = obstacle.RadiusA + change * t;
            if (far < radius)
                point = centre + (far > 1e-3f ? away / far : fallback) * radius;
        }
        return point;
    }

    private static Sweep Slice(in Sweep link, float a, float b) =>
        new(Vector3.Lerp(link.A, link.B, a), Vector3.Lerp(link.A, link.B, b),
            float.Lerp(link.RadiusA, link.RadiusB, a), float.Lerp(link.RadiusA, link.RadiusB, b));
}
