using System.Collections.Concurrent;
using System.Collections.Immutable;

namespace Ape.Posing;

/// <summary>One bone of a <see cref="PoseRig"/>: its name, its parent's index (-1 for a root) and its rest transform under its parent.</summary>
public readonly record struct RigBone(string Name, short Parent, MotionTransform Reference);

/// <summary>
/// All the posing solvers need of a skeleton: bone names, parents before their children, and the rest pose in local space (the skeleton's
/// own, not one scaled by Customize+). Make one per skeleton and keep it, as it keeps what the solvers work out from it. Any thread.
/// </summary>
public sealed class PoseRig(ImmutableArray<RigBone> bones)
{
    private ConcurrentDictionary<string, ArmBones?>? arms;

    public ImmutableArray<RigBone> Bones { get; } = bones;

    /// <summary>Every bone's model-space transform in the rest pose: a new array each time.</summary>
    public MotionTransform[] RestModel() => MotionMath.ModelSpace(this, Bones.Select(bone => bone.Reference).ToArray());

    /// <summary>The arms by hand (<see cref="ArmBones.For"/>); null for a hand without one.</summary>
    internal ConcurrentDictionary<string, ArmBones?> Arms => LazyInitializer.EnsureInitialized(ref arms, static () => new(StringComparer.Ordinal));
}
