using System.Numerics;

namespace Ape.Posing;

/// <summary>
/// Bends a pin's chain on one pose so its end reaches an aim, and holds the end's turn. Works on a
/// sample's local transforms and their model space side by side: it rewrites chain bones' local
/// rotations and refreshes model space below them, parents before children, as
/// <see cref="MotionMath.ModelSpace(PoseRig, ReadOnlySpan{MotionTransform})"/> composes it. A limb's turns are the smallest rotations between
/// a segment's old and new direction, the upper bone also rolled so the mid joint only bends about its own
/// hinge, so the lower bone keeps its twist; a chain's even curl turns every bone
/// about one axis, which twists a bent chain's bones a little. Bone lengths come from the pose and never
/// change. A limb's knee or elbow points where the limb naturally bends it for the line to the aim (<see cref="LimbSwing.Natural"/>),
/// near the pose's own spot as the motion has it, bends only forward, as far as <see cref="MaxBend"/>, and turns about the line to
/// the aim by a bend angle; other chains have no limits and spread the bend over their bones. Pure.
/// </summary>
public static partial class PinSolver
{
    private const float Tiny = 1e-6f;

    /// <summary><see cref="SoftDistance(float, float)"/> with a soft zone <paramref name="zone"/> long; none never goes past reach.</summary>
    public static float SoftDistance(float d, float reach, float zone)
    {
        if (d <= reach - zone)
            return d;
        if (zone <= Tiny)
            return Math.Min(d, reach);
        return reach - zone + zone * (1 - MathF.Exp(-(d - reach + zone) / zone));
    }

    /// <summary>The smallest rotation taking direction <paramref name="from"/> to direction <paramref name="to"/>.</summary>
    public static Quaternion Between(Vector3 from, Vector3 to)
    {
        from = Vector3.Normalize(from);
        to = Vector3.Normalize(to);
        var dot = Vector3.Dot(from, to);
        if (dot < -1 + 1e-6f)
        {
            // Opposite: any axis at right angles will do.
            var axis = Vector3.Cross(Vector3.UnitX, from);
            if (axis.Length() < 1e-3f)
                axis = Vector3.Cross(Vector3.UnitY, from);
            return Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.PI);
        }
        var cross = Vector3.Cross(from, to);
        return Quaternion.Normalize(new Quaternion(cross.X, cross.Y, cross.Z, 1 + dot));
    }
}
