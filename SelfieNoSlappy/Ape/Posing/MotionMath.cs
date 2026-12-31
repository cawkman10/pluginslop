using System.Numerics;

namespace Ape.Posing;

/// <summary>
/// Pose maths on <see cref="MotionTransform"/>s: interpolation, turns, and moving a pose between local and model
/// space. A child's position is turned by the parent's rotation and added, rotations and scales are multiplied: a parent's
/// scale doesn't stretch the child's offset, unlike in a product of matrices. Pure.
/// </summary>
public static partial class MotionMath
{
    /// <summary>Bone indices by name.</summary>
    public static Dictionary<string, int> Index(PoseRig skeleton)
    {
        var index = new Dictionary<string, int>(skeleton.Bones.Length, StringComparer.Ordinal);
        for (var i = 0; i < skeleton.Bones.Length; i++)
            index[skeleton.Bones[i].Name] = i;
        return index;
    }

    /// <summary>Uniform interpolation: positions and scales on a line, rotations the short way round.</summary>
    public static MotionTransform Lerp(MotionTransform from, MotionTransform to, float t) =>
        new(Vector3.Lerp(from.Position, to.Position, t), Slerp(from.Rotation, to.Rotation, t), Vector3.Lerp(from.Scale, to.Scale, t));

    public static Quaternion Slerp(Quaternion from, Quaternion to, float t)
    {
        from = Quaternion.Normalize(from);
        return Quaternion.Normalize(Quaternion.Slerp(from, Align(Quaternion.Normalize(to), from), t));
    }

    /// <summary><paramref name="q"/>, or its negation when that is closer to <paramref name="reference"/>: the same orientation.</summary>
    public static Quaternion Align(Quaternion q, Quaternion reference) => Quaternion.Dot(q, reference) < 0 ? -q : q;

    /// <summary>Every bone's model-space transform from its local one.</summary>
    public static MotionTransform[] ModelSpace(PoseRig skeleton, ReadOnlySpan<MotionTransform> local)
    {
        var model = new MotionTransform[local.Length];
        ModelSpace(skeleton, local, model);
        return model;
    }

    /// <summary>
    /// Every bone's model-space transform from its local one, written into <paramref name="model"/>: a buffer the caller keeps to
    /// itself and refills.
    /// </summary>
    public static void ModelSpace(PoseRig skeleton, ReadOnlySpan<MotionTransform> local, Span<MotionTransform> model)
    {
        var bones = skeleton.Bones;
        if (local.Length != bones.Length || model.Length != bones.Length)
            throw new InvalidDataException("The pose does not match the skeleton.");
        for (var b = 0; b < local.Length; b++)
        {
            var parent = bones[b].Parent;
            model[b] = parent < 0 ? local[b] : Compose(model[parent], local[b]);
        }
    }

    /// <summary>A child's model transform from its parent's and its own local one.</summary>
    public static MotionTransform Compose(MotionTransform parent, MotionTransform local) =>
        new(parent.Position + Vector3.Transform(local.Position, parent.Rotation),
            Quaternion.Normalize(parent.Rotation * local.Rotation), parent.Scale * local.Scale);

    /// <summary>A child's local transform from its parent's and its own model one.</summary>
    public static MotionTransform Relative(MotionTransform parent, MotionTransform model)
    {
        var inverse = Quaternion.Inverse(Quaternion.Normalize(parent.Rotation));
        return new(Vector3.Transform(model.Position - parent.Position, inverse),
            Quaternion.Normalize(inverse * model.Rotation), Divide(model.Scale, parent.Scale));
    }

    /// <summary>The smooth ease from 0 to 1 over <paramref name="t"/> in [0, 1]: the solvers' fades.</summary>
    public static float SmoothStep(float t) => t * t * (3 - 2 * t);

    private static Vector3 Divide(Vector3 value, Vector3 by) => new(
        Math.Abs(by.X) < 1e-12f ? value.X : value.X / by.X,
        Math.Abs(by.Y) < 1e-12f ? value.Y : value.Y / by.Y,
        Math.Abs(by.Z) < 1e-12f ? value.Z : value.Z / by.Z);
}
