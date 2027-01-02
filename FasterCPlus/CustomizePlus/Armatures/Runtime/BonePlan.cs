using CustomizePlus.Armatures.Data;
using CustomizePlus.Core.Data;
using CustomizePlus.Core.Extensions;
using FFXIVClientStructs.Havok.Animation.Rig;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace CustomizePlus.Armatures.Runtime;

internal enum BoneOpKind : byte
{
    /// <summary> Linked to a template, but currently without any effect. </summary>
    Nothing,

    /// <summary> Only changes the bone itself. </summary>
    Single,

    /// <summary> Changes the bone and moves everything below it. </summary>
    Propagating,

    /// <summary> First bone of the first partial skeleton, which changes the scale of the whole draw object instead. </summary>
    Root,
}

/// <summary> Everything needed to apply the edits of one bone, worked out ahead of time. </summary>
internal sealed class BoneOp(ModelBone bone, BoneTransform source, bool isRoot)
{
    public readonly int Index = bone.BoneIndex;
    public readonly BoneTransform Source = source;
    public readonly byte[] Name = BoneNames.Bytes(bone.BoneName);

    private readonly ModelBone _bone = bone;
    private readonly bool _isRoot = isRoot;

    /// <summary> Indices of all bones below this one in the same partial skeleton, in ascending order. </summary>
    public int[] Descendants = [];
    private bool _hasDescendants;

    public BoneOpKind Kind;
    public bool PropagateRotation;
    public bool PropagateScale;
    public bool ChildScalingIndependent;

    public Vector3 Translation;
    public Quaternion Rotation;
    public Vector3 Scaling;
    public Vector3 ChildScaling;

    private int _revision = -1;

    /// <summary> Pick up changes made to the transform since the last call, for example by the live editor. </summary>
    public void Refresh()
    {
        if (_revision == Source.Revision)
            return;

        _revision = Source.Revision;

        Translation = Source.Translation;
        Rotation = Source.Rotation.ToQuaternion();
        Scaling = Source.Scaling;
        ChildScaling = Source.ChildScaling;
        ChildScalingIndependent = Source.ChildScalingIndependent;
        PropagateRotation = Source.PropagateRotation && !Source.Rotation.Equals(Vector3.Zero);
        PropagateScale = Source.PropagateScale
            && (!Scaling.Equals(Vector3.One) || (ChildScalingIndependent && !ChildScaling.Equals(Vector3.One)));

        if (_isRoot)
            Kind = _bone.IsModifiedScale() ? BoneOpKind.Root : BoneOpKind.Nothing;
        else if (!Source.IsEdited())
            Kind = BoneOpKind.Nothing;
        else if (Source.PropagateTranslation || Source.PropagateRotation || Source.PropagateScale)
            Kind = BoneOpKind.Propagating;
        else
            Kind = BoneOpKind.Single;

        if (Kind == BoneOpKind.Propagating && !_hasDescendants)
        {
            Descendants = _bone.GetDescendants().Select(x => x.BoneIndex).ToArray();
            Array.Sort(Descendants);
            _hasDescendants = true;
        }
    }
}

/// <summary> Only the edited bones of an armature, sorted by partial skeleton and in the order they have to be applied in. </summary>
internal sealed class BonePlan
{
    /// <summary> Null for partial skeletons without any edited bone. </summary>
    public readonly BoneOp[]?[] Partials;

    /// <summary> The n_root edit whose translation moves the whole character, if there is any. </summary>
    public readonly BoneTransform? RootTransform;

    private int _revision;

    public BonePlan(Armature armature)
    {
        Partials = new BoneOp[armature.PartialSkeletonCount][];
        for (var i = 0; i < Partials.Length; ++i)
        {
            List<BoneOp>? ops = null;
            foreach (var bone in armature[i])
            {
                if (bone.CustomizedTransform != null)
                    (ops ??= []).Add(new BoneOp(bone, bone.CustomizedTransform, i == 0 && bone.BoneIndex == 0));
            }

            Partials[i] = ops?.ToArray();
        }

        RootTransform = armature.GetAppliedBoneTransform(Constants.RootBoneName);
        _revision = BoneTransform.GlobalRevision;
        RefreshAll();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Refresh()
    {
        var revision = BoneTransform.GlobalRevision;
        if (_revision == revision)
            return;

        _revision = revision;
        RefreshAll();
    }

    private void RefreshAll()
    {
        foreach (var partial in Partials)
        {
            if (partial == null)
                continue;

            foreach (var op in partial)
                op.Refresh();
        }
    }
}

/// <summary> Reads bone names from game memory without creating a new string every time. </summary>
internal static unsafe class BoneNames
{
    private static readonly Dictionary<string, byte[]> Utf8 = new();
    private static readonly Dictionary<ulong, (string Name, byte[] Utf8)> Known = new();
    private static readonly System.Threading.Lock Gate = new();

    public static byte[] Bytes(string name)
    {
        lock (Gate)
        {
            if (!Utf8.TryGetValue(name, out var bytes))
                Utf8[name] = bytes = Encoding.UTF8.GetBytes(name);
            return bytes;
        }
    }

    /// <summary> Address of the null-terminated name. The lowest bit of the pointer is used as an ownership flag by havok. </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte* Pointer(hkaBone* bones, int index)
        => (byte*)(*(nint*)(bones + index) & ~1);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool Matches(hkaBone* bones, int index, byte[] name)
    {
        var pointer = Pointer(bones, index);
        if (pointer == null)
            return false;

        // Compare byte by byte up to the first difference, so nothing behind the end of a shorter string is ever read.
        for (var i = 0; i < name.Length; ++i)
        {
            if (pointer[i] != name[i])
                return false;
        }

        return pointer[name.Length] == 0;
    }

    public static string? Read(hkaBone* bones, int index)
    {
        var pointer = Pointer(bones, index);
        if (pointer == null)
            return null;

        var span = MemoryMarshal.CreateReadOnlySpanFromNullTerminated(pointer);
        var hash = 14695981039346656037UL;
        foreach (var b in span)
            hash = (hash ^ b) * 1099511628211UL;

        lock (Gate)
        {
            if (Known.TryGetValue(hash, out var known) && span.SequenceEqual(known.Utf8))
                return known.Name;

            var name = Encoding.UTF8.GetString(span);
            Known[hash] = (name, span.ToArray());
            return name;
        }
    }
}
