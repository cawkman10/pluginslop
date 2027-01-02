using CustomizePlus.Armatures.Data;
using CustomizePlus.Game.Services.GPose.ExternalTools;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using static FFXIVClientStructs.Havok.Animation.Rig.hkaPose;

namespace CustomizePlus.Armatures.Runtime;

/// <summary> Which parts of the pose are currently held in place by Anamnesis. Has to be read once per frame only. </summary>
internal readonly struct FrozenParts
{
    public readonly bool Position = PosingModeDetectService.IsAnamnesisPositionFrozen;
    public readonly bool Rotation = PosingModeDetectService.IsAnamnesisRotationFrozen;
    public readonly bool Scale = PosingModeDetectService.IsAnamnesisScalingFrozen;

    public FrozenParts()
    {
    }
}

/// <summary>
/// Writes bone edits into a pose.
/// The game's own functions for this look through all bones of the skeleton for every single bone they are asked for
/// and take transforms apart through a general matrix decomposition. Everything here does the same thing without the detour,
/// only the rare degenerate transforms (for example bones with a negative scale) still go through the game.
/// </summary>
internal static unsafe class PoseWriter
{
    private const uint LocalDirty = 1;
    private const uint ModelDirty = 2;

    /// <summary> Same memory layout as hkQsTransformf. </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Transform
    {
        public Vector4 Translation;
        public Quaternion Rotation;
        public Vector4 Scale;
    }

    public static void Apply(hkaPose* pose, BoneOp op, int boneCount, in FrozenParts frozen)
    {
        if (op.Kind == BoneOpKind.Single)
        {
            if (pose->ModelInSync != 0)
                Modify((Transform*)pose->ModelPose.Data + op.Index, op, frozen);
        }
        else if (op.Kind == BoneOpKind.Propagating)
        {
            // The pose can't be changed in this state, but asking for the bone still has its effect on the dirty flags.
            if (pose->ModelInSync == 0)
                pose->AccessBoneModelSpace(op.Index, PropagateOrNot.DontPropagate);
            else
                ApplyPropagating(pose, op, boneCount, frozen);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Modify(Transform* target, BoneOp op, in FrozenParts frozen)
    {
        if (!frozen.Scale)
            target->Scale *= new Vector4(op.Scaling, 1f);

        if (!frozen.Rotation)
            target->Rotation = Quaternion.Multiply(target->Rotation, op.Rotation);

        if (!frozen.Position)
            target->Translation += Vector4.Transform(op.Translation, target->Rotation);
    }

    private static void ApplyPropagating(hkaPose* pose, BoneOp op, int boneCount, in FrozenParts frozen)
    {
        var bones = (Transform*)pose->ModelPose.Data;
        var flags = pose->BoneFlags.Data;

        // Never the case while the model pose is in sync, but reading a stale bone would be worse than checking.
        if ((flags[op.Index] & ModelDirty) != 0)
            pose->AccessBoneModelSpace(op.Index, PropagateOrNot.DontPropagate);

        flags[op.Index] = LocalDirty;
        pose->LocalInSync = 0;

        var target = bones + op.Index;
        var initialPosition = target->Translation.AsVector128().AsVector3();
        var initialRotation = target->Rotation;
        var initialScale = target->Scale.AsVector128().AsVector3();

        Modify(target, op, frozen);

        var sourcePosition = target->Translation.AsVector128().AsVector3();
        var deltaPosition = sourcePosition - initialPosition;
        var newOrigin = deltaPosition + sourcePosition;

        var rotate = op.PropagateRotation;
        var deltaRotation = rotate ? Quaternion.Divide(target->Rotation, initialRotation) : Quaternion.Identity;

        var scale = op.PropagateScale;
        var deltaScale = Vector3.One;
        var uniform = true;
        if (scale)
        {
            var childScale = op.ChildScalingIndependent ? initialScale * op.ChildScaling : target->Scale.AsVector128().AsVector3();
            deltaScale = childScale / initialScale;
            uniform = MathF.Abs(deltaScale.X - deltaScale.Y) <= 1e-6f * MathF.Abs(deltaScale.X)
                && MathF.Abs(deltaScale.X - deltaScale.Z) <= 1e-6f * MathF.Abs(deltaScale.X);
        }

        var flat = scale && IsFlat(deltaScale);

        var motion = new Motion(sourcePosition, newOrigin, deltaScale, deltaRotation, scale, rotate);
        var stretch = scale && !uniform;
        var batch = stackalloc Transform*[BatchSize];
        var batched = 0;

        foreach (var index in op.Descendants)
        {
            if (index >= boneCount)
                break;

            if ((flags[index] & ModelDirty) != 0)
                pose->AccessBoneModelSpace(index, PropagateOrNot.DontPropagate);
            flags[index] = LocalDirty;

            var bone = bones + index;
            if (flat || IsFlat(bone->Scale.AsVector128().AsVector3()))
            {
                Fallback(bone, motion);
            }
            else if (stretch)
            {
                batch[batched++] = bone;
                if (batched < BatchSize)
                    continue;

                StretchAndMove(batch, batched, motion);
                batched = 0;
            }
            else
            {
                if (scale)
                    bone->Scale *= new Vector4(deltaScale, 1f);
                Move(bone, motion);
            }
        }

        if (batched > 0)
            StretchAndMove(batch, batched, motion);
    }

    /// <summary> What happens to everything below a bone. </summary>
    private readonly struct Motion(Vector3 source, Vector3 newOrigin, Vector3 deltaScale, Quaternion deltaRotation, bool scale, bool rotate)
    {
        public readonly Vector3 Source = source;
        public readonly Vector3 NewOrigin = newOrigin;
        public readonly Vector3 DeltaScale = deltaScale;
        public readonly Quaternion DeltaRotation = deltaRotation;
        public readonly bool Scale = scale;
        public readonly bool Rotate = rotate;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Move(Transform* bone, in Motion motion)
    {
        var offset = bone->Translation.AsVector128().AsVector3() - motion.Source;
        if (motion.Scale)
            offset *= motion.DeltaScale;

        if (motion.Rotate)
        {
            bone->Rotation = Quaternion.Normalize(Quaternion.Multiply(motion.DeltaRotation, bone->Rotation));
            offset = Vector3.Transform(offset, motion.DeltaRotation);
        }

        bone->Translation = new Vector4(motion.NewOrigin + offset, 1f);
    }

    /// <summary> There is no rotation to be found in something without any thickness, what comes out of it is up to the game. </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsFlat(Vector3 scale)
    {
        scale = Vector3.Abs(scale);
        return !(MathF.Min(scale.X, MathF.Min(scale.Y, scale.Z)) > 1e-6f);
    }

    private const int BatchSize = 8;

    /// <summary> Move bones after stretching them along the axes of the model. </summary>
    private static void StretchAndMove(Transform** bones, int count, in Motion motion)
    {
        var done = Stretch(bones, count, motion.DeltaScale);
        for (var i = 0; i < count; ++i)
        {
            if ((done & (1u << i)) != 0)
                Move(bones[i], motion);
            else
                Fallback(bones[i], motion);
        }
    }

    /// <summary>
    /// Stretch up to eight bones at once along the axes of the model, which are usually not their own axes.
    /// The result is split into the closest rotation and the scale that remains, like havok does it.
    /// </summary>
    /// <returns> A bit for each bone that is done. Mirrored or (almost) flat ones are not and have not been changed. </returns>
    private static uint Stretch(Transform** bones, int count, Vector3 stretch)
    {
        var values = stackalloc float[BatchSize * 7];
        for (var i = 0; i < BatchSize; ++i)
        {
            var bone = bones[i < count ? i : 0];
            values[i] = bone->Rotation.X;
            values[i + 8] = bone->Rotation.Y;
            values[i + 16] = bone->Rotation.Z;
            values[i + 24] = bone->Rotation.W;
            values[i + 32] = bone->Scale.X;
            values[i + 40] = bone->Scale.Y;
            values[i + 48] = bone->Scale.Z;
        }

        var one = Vector256<float>.One;
        var x = Vector256.Load(values);
        var y = Vector256.Load(values + 8);
        var z = Vector256.Load(values + 16);
        var w = Vector256.Load(values + 24);
        var (x2, y2, z2) = (x + x, y + y, z + z);
        var (xx, yy, zz) = (x * x2, y * y2, z * z2);
        var (xy, xz, yz) = (x * y2, x * z2, y * z2);
        var (wx, wy, wz) = (w * x2, w * y2, w * z2);

        // Columns of the rotation matrix, scaled by the bone's own scale and stretched afterwards.
        var stretchAxes = new Columns(Vector256.Create(stretch.X), Vector256.Create(stretch.Y), Vector256.Create(stretch.Z));
        var m0 = new Columns(one - yy - zz, xy + wz, xz - wy) * stretchAxes * Vector256.Load(values + 32);
        var m1 = new Columns(xy - wz, one - xx - zz, yz + wx) * stretchAxes * Vector256.Load(values + 40);
        var m2 = new Columns(xz + wy, yz - wx, one - xx - yy) * stretchAxes * Vector256.Load(values + 48);

        // Newton iteration towards the closest orthogonal matrix. Converges quadratically, usually within three or four steps.
        var (a, b, c) = (m0, m1, m2);
        var valid = Vector256<float>.AllBitsSet;
        var pending = valid;
        for (var i = 0; i < 12; ++i)
        {
            var bc = Columns.Cross(b, c);
            var ca = Columns.Cross(c, a);
            var ab = Columns.Cross(a, b);
            var (aa, bb, cc) = (Columns.Dot(a, a), Columns.Dot(b, b), Columns.Dot(c, c));
            var determinant = Columns.Dot(a, bc);

            valid &= Vector256.GreaterThan(determinant, Vector256<float>.Zero)
                & Vector256.GreaterThan(determinant * determinant, Vector256.Create(1e-6f) * aa * bb * cc);
            pending &= valid;
            if (pending.ExtractMostSignificantBits() == 0)
                break;

            var inverse = one / determinant;
            var inverseSize = (Columns.Dot(bc, bc) + Columns.Dot(ca, ca) + Columns.Dot(ab, ab)) * inverse * inverse;
            var gamma = Vector256.Sqrt(Vector256.Sqrt(inverseSize / (aa + bb + cc)));
            var half = Vector256.Create(0.5f) * gamma;
            var halfInverse = Vector256.Create(0.5f) / gamma * inverse;

            var nextA = a * half + bc * halfInverse;
            var nextB = b * half + ca * halfInverse;
            var nextC = c * half + ab * halfInverse;

            var (da, db, dc) = (nextA - a, nextB - b, nextC - c);
            var change = Columns.Dot(da, da) + Columns.Dot(db, db) + Columns.Dot(dc, dc);
            (a, b, c) = (nextA, nextB, nextC);

            pending &= ~Vector256.LessThan(change, Vector256.Create(1e-7f));
        }

        var done = valid.ExtractMostSignificantBits() & ~pending.ExtractMostSignificantBits();
        if (done == 0)
            return 0;

        // The rotation as a quaternion, from whichever of its parts is the largest.
        var (m00, m11, m22) = (a.X, b.Y, c.Z);
        var byW = Vector256.GreaterThan(m00 + m11 + m22, Vector256<float>.Zero);
        var byX = Vector256.GreaterThanOrEqual(m00, m11) & Vector256.GreaterThanOrEqual(m00, m22);
        var byY = Vector256.GreaterThanOrEqual(m11, m22);
        var (sumXy, sumXz, sumYz) = (a.Y + b.X, a.Z + c.X, b.Z + c.Y);
        var (wX, wY, wZ) = (b.Z - c.Y, c.X - a.Z, a.Y - b.X);

        x = Select(byW, wX, byX, one + m00 - m11 - m22, byY, sumXy, sumXz);
        y = Select(byW, wY, byX, sumXy, byY, one + m11 - m00 - m22, sumYz);
        z = Select(byW, wZ, byX, sumXz, byY, sumYz, one + m22 - m00 - m11);
        w = Select(byW, one + m00 + m11 + m22, byX, wX, byY, wY, wZ);
        var normalize = one / Vector256.Sqrt(x * x + y * y + z * z + w * w);

        (x * normalize).Store(values);
        (y * normalize).Store(values + 8);
        (z * normalize).Store(values + 16);
        (w * normalize).Store(values + 24);
        Columns.Dot(a, m0).Store(values + 32);
        Columns.Dot(b, m1).Store(values + 40);
        Columns.Dot(c, m2).Store(values + 48);

        for (var i = 0; i < count; ++i)
        {
            if ((done & (1u << i)) == 0)
                continue;

            bones[i]->Rotation = new Quaternion(values[i], values[i + 8], values[i + 16], values[i + 24]);
            bones[i]->Scale = new Vector4(values[i + 32], values[i + 40], values[i + 48], 1f);
        }

        return done;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector256<float> Select(Vector256<float> first, Vector256<float> ifFirst, Vector256<float> second, Vector256<float> ifSecond,
        Vector256<float> third, Vector256<float> ifThird, Vector256<float> otherwise)
        => Vector256.ConditionalSelect(first, ifFirst,
            Vector256.ConditionalSelect(second, ifSecond, Vector256.ConditionalSelect(third, ifThird, otherwise)));

    /// <summary> The same column of eight matrices. </summary>
    private readonly struct Columns(Vector256<float> x, Vector256<float> y, Vector256<float> z)
    {
        public readonly Vector256<float> X = x;
        public readonly Vector256<float> Y = y;
        public readonly Vector256<float> Z = z;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Columns operator +(in Columns a, in Columns b)
            => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Columns operator -(in Columns a, in Columns b)
            => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Columns operator *(in Columns a, in Columns b)
            => new(a.X * b.X, a.Y * b.Y, a.Z * b.Z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Columns operator *(in Columns a, Vector256<float> b)
            => new(a.X * b, a.Y * b, a.Z * b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector256<float> Dot(in Columns a, in Columns b)
            => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Columns Cross(in Columns a, in Columns b)
            => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    }

    /// <summary> The original way through the game's matrix functions. </summary>
    private static void Fallback(Transform* bone, in Motion motion)
    {
        var scaleMatrix = Matrix4x4.CreateScale(motion.DeltaScale, Vector3.Zero);
        var matrix = InteropAlloc.GetMatrix((hkQsTransformf*)bone) * scaleMatrix;
        var offset = Vector3.Transform(bone->Translation.AsVector128().AsVector3() - motion.Source, scaleMatrix);

        if (motion.Rotate)
        {
            matrix *= Matrix4x4.CreateFromQuaternion(motion.DeltaRotation);
            offset = Vector3.Transform(offset, motion.DeltaRotation);
        }

        matrix.Translation = motion.NewOrigin + offset;
        InteropAlloc.SetMatrix((hkQsTransformf*)bone, matrix);
    }
}
