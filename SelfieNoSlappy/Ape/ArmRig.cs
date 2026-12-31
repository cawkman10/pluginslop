using System.Numerics;

namespace Ape;

/// <summary>
/// One arm of one body, read once from its bones and mesh. The bones are found by the game's names. The
/// solver works in body space: the model axes as the chest carries them, from the collarbone's pivot, in
/// common-space metres.
/// </summary>
public sealed partial class ArmRig {

    internal const float Degree = MathF.PI / 180;

    internal static Quaternion Axes(Vector3 x, Vector3 y, Vector3 z) => Quaternion.CreateFromRotationMatrix(
        new(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1));

    /// <summary>The turn that takes X to a and Y to b, which are square to each other.</summary>
    internal static Quaternion Basis(Vector3 a, Vector3 b) => Axes(a, b, Vector3.Cross(a, b));
}
