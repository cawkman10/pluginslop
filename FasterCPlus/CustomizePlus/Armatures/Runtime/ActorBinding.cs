using CustomizePlus.Armatures.Data;
using CustomizePlus.Core.Data;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.Havok.Animation.Rig;
using Penumbra.GameData.Interop;
using System.Runtime.CompilerServices;

namespace CustomizePlus.Armatures.Runtime;

/// <summary> Identifies the havok skeleton of a partial skeleton well enough to notice when it is replaced. </summary>
internal readonly unsafe struct SkeletonKey(hkaSkeleton* skeleton) : IEquatable<SkeletonKey>
{
    private readonly nint _skeleton = (nint)skeleton;
    private readonly nint _bones = skeleton == null ? 0 : (nint)skeleton->Bones.Data;
    private readonly int _count = skeleton == null ? 0 : skeleton->Bones.Length;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(SkeletonKey other)
        => _skeleton == other._skeleton && _bones == other._bones && _count == other._count;
}

/// <summary> Connects an armature with one game object it is applied to. In GPose and cutscenes there can be several per armature. </summary>
internal sealed unsafe class ActorBinding(Actor actor)
{
    private struct Partial
    {
        public SkeletonKey Key;

        /// <summary> Whether the bone at the index of the edit really is the bone meant by the edit. Null if not checked yet. </summary>
        public bool[]? Usable;

        public int NextCheck;
    }

    public readonly Actor Actor = actor;

    /// <summary> Whether the scale of the root bone may be applied, null if it has to be found out again. </summary>
    public bool? HasScalableRoot;

    private BonePlan? _plan;
    private Partial[] _partials = [];

    public void Apply(BonePlan plan, in FrozenParts frozen, Func<ActorBinding, bool> hasScalableRoot)
    {
        var cBase = Actor.Model.AsCharacterBase;
        if (cBase == null)
            return;

        var skeleton = cBase->Skeleton;
        if (skeleton == null)
            return;

        if (!ReferenceEquals(_plan, plan))
        {
            _plan = plan;
            _partials = new Partial[plan.Partials.Length];
        }

        var count = Math.Min(skeleton->PartialSkeletonCount, plan.Partials.Length);
        for (var i = 0; i < count; ++i)
        {
            var ops = plan.Partials[i];
            if (ops == null)
                continue;

            var pose = skeleton->PartialSkeletons[i].GetHavokPose(Constants.TruePoseIndex);
            if (pose == null)
                continue;

            var bones = pose->Skeleton->Bones.Data;
            var boneCount = pose->Skeleton->Bones.Length;
            ref var partial = ref _partials[i];
            var usable = Validate(ref partial, new SkeletonKey(pose->Skeleton), ops, bones, boneCount);

            for (var j = 0; j < ops.Length; ++j)
            {
                if (!usable[j])
                    continue;

                var op = ops[j];
                if (op.Kind != BoneOpKind.Root)
                    PoseWriter.Apply(pose, op, boneCount, frozen);
                else if (HasScalableRoot ??= hasScalableRoot(this))
                    cBase->DrawObject.Object.Scale = op.Scaling;
            }
        }
    }

    /// <summary>
    /// Bone names are only compared when the skeleton was replaced.
    /// One more name per frame is compared on top, in case a different skeleton ever ends up at the exact same address.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool[] Validate(ref Partial partial, in SkeletonKey key, BoneOp[] ops, hkaBone* bones, int boneCount)
    {
        if (partial.Usable != null && partial.Key.Equals(key))
        {
            if (++partial.NextCheck >= ops.Length)
                partial.NextCheck = 0;

            var op = ops[partial.NextCheck];
            if (partial.Usable[partial.NextCheck] == (op.Index < boneCount && BoneNames.Matches(bones, op.Index, op.Name)))
                return partial.Usable;
        }

        partial.Key = key;
        partial.Usable = new bool[ops.Length];
        for (var i = 0; i < ops.Length; ++i)
            partial.Usable[i] = ops[i].Index < boneCount && BoneNames.Matches(bones, ops[i].Index, ops[i].Name);

        return partial.Usable;
    }
}

/// <summary> Remembers the state of the skeleton an armature was built from, so that it only has to be compared in detail after a change. </summary>
internal sealed unsafe class SkeletonWatch
{
    private const int HairPartial = 2;

    private nint _skeleton;
    private (nint Pose, SkeletonKey Key)[] _partials = [];
    private byte[][] _hairNames = [];
    private int _nextHairCheck;

    public void Forget()
        => _skeleton = 0;

    public void Remember(CharacterBase* cBase, Armature armature)
    {
        var skeleton = cBase->Skeleton;
        _skeleton = (nint)skeleton;
        if (skeleton == null)
            return;

        if (_partials.Length != skeleton->PartialSkeletonCount)
            _partials = new (nint, SkeletonKey)[skeleton->PartialSkeletonCount];

        for (var i = 0; i < _partials.Length; ++i)
        {
            var pose = skeleton->PartialSkeletons[i].GetHavokPose(Constants.TruePoseIndex);
            _partials[i] = ((nint)pose, pose == null ? default : new SkeletonKey(pose->Skeleton));
        }

        _hairNames = armature.PartialSkeletonCount > HairPartial && _partials.Length > HairPartial && _partials[HairPartial].Pose != 0
            ? armature[HairPartial].Select(x => BoneNames.Bytes(x.BoneName)).ToArray()
            : [];
    }

    public bool IsSame(CharacterBase* cBase)
    {
        var skeleton = cBase->Skeleton;
        if (_skeleton == 0 || (nint)skeleton != _skeleton || skeleton->PartialSkeletonCount != _partials.Length)
            return false;

        for (var i = 0; i < _partials.Length; ++i)
        {
            var pose = skeleton->PartialSkeletons[i].GetHavokPose(Constants.TruePoseIndex);
            ref var known = ref _partials[i];
            if ((nint)pose != known.Pose || (pose != null && !known.Key.Equals(new SkeletonKey(pose->Skeleton))))
                return false;

            // Different hairstyles can have the same amount of bones, so one of their names is looked at each frame.
            if (i == HairPartial && pose != null && _hairNames.Length > 0)
            {
                if (++_nextHairCheck >= _hairNames.Length)
                    _nextHairCheck = 0;
                if (!BoneNames.Matches(pose->Skeleton->Bones.Data, _nextHairCheck, _hairNames[_nextHairCheck]))
                    return false;
            }
        }

        return true;
    }
}
