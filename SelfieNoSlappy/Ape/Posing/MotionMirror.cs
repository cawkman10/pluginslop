using System.Numerics;

namespace Ape.Posing;

/// <summary>
/// Left and right on a skeleton: a bone's twin and side from its name, the bone above both twins,
/// and rotations and positions mirrored across the character's middle. Pure.
/// </summary>
public static class MotionMirror
{

    /// <summary>A position or move mirrored across the character's middle at rest.</summary>
    public static Vector3 Position(Vector3 position) => new(-position.X, position.Y, position.Z);
}
