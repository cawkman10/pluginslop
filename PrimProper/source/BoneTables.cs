using System;
using System.Collections;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace GrabbySlappy;

/// <summary>Some of a skeleton's bones, by index: a bit for each, and the order they came in. As a HashSet is used, at a tenth of its price -
/// every bone that's moved is put in one, some thousand times a frame for each character posed.</summary>
internal sealed class BoneSet : IEnumerable<int> {
    private ulong[] bits = new ulong[8];
    private int[] order = new int[64];
    private int count;

    public BoneSet() { }
    public BoneSet(IEnumerable<int> of) { foreach(var bone in of) Add(bone); }
    public BoneSet(int[] of) { foreach(var bone in of) Add(bone); }

    public int Count => count;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Contains(int bone) => (uint)(bone >> 6) < (uint)bits.Length && (bits[bone >> 6] >> (bone & 63) & 1) != 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Add(int bone) {
        var word = bone >> 6;
        if((uint)word >= (uint)bits.Length || count == order.Length) return Grown(bone);
        ref var its = ref bits[word];
        var bit = 1ul << (bone & 63);
        if((its & bit) != 0) return false;
        its |= bit;
        order[count++] = bone;
        return true;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool Grown(int bone) {
        ArgumentOutOfRangeException.ThrowIfNegative(bone);
        if(Contains(bone)) return false;
        if(bone >> 6 >= bits.Length) Array.Resize(ref bits, Math.Max(bits.Length * 2, (bone >> 6) + 1));
        if(count == order.Length) Array.Resize(ref order, count * 2);
        return Add(bone);
    }

    /// <summary>All of these.</summary>
    public void Add(ReadOnlySpan<int> bones) { foreach(var bone in bones) Add(bone); }
    public void UnionWith(BoneSet others) => Add(others.order.AsSpan(0, others.count));
    public void UnionWith(IEnumerable<int> others) { foreach(var bone in others) Add(bone); }

    public bool Remove(int bone) {
        if(!Contains(bone)) return false;
        bits[bone >> 6] &= ~(1ul << (bone & 63));
        var at = Array.IndexOf(order, bone, 0, count);
        Array.Copy(order, at + 1, order, at, --count - at);
        return true;
    }

    public void Clear() {
        if(count == 0) return;
        Array.Clear(bits);
        count = 0;
    }

    public Enumerator GetEnumerator() => new(this);
    IEnumerator<int> IEnumerable<int>.GetEnumerator() => GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public struct Enumerator(BoneSet of) : IEnumerator<int> {
        private int at = -1;
        public readonly int Current => of.order[at];
        readonly object IEnumerator.Current => Current;
        public bool MoveNext() => ++at < of.count;
        public void Reset() => at = -1;
        public readonly void Dispose() { }
    }
}

/// <summary>Something for some of a skeleton's bones, by index: as a Dictionary is used, read and written straight at its place.</summary>
internal sealed class BoneMap<T> : IEnumerable<KeyValuePair<int, T>> where T : struct {
    private readonly BoneSet there = new();
    private T[] kept;

    public BoneMap() => kept = new T[128];
    public BoneMap(int room) => kept = new T[Math.Max(room, 128)];

    public int Count => there.Count;
    public BoneSet Keys => there;
    public bool ContainsKey(int bone) => there.Contains(bone);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGetValue(int bone, out T value) {
        if(there.Contains(bone)) { value = kept[bone]; return true; }
        value = default;
        return false;
    }

    /// <summary>The one kept for it, in place: only for a bone that's there.</summary>
    public ref T At(int bone) => ref kept[bone];

    public T this[int bone] {
        get => there.Contains(bone) ? kept[bone] : throw new KeyNotFoundException();
        set => Put(bone, value);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Put(int bone, in T value) {
        there.Add(bone);
        if(bone >= kept.Length) Array.Resize(ref kept, Math.Max(kept.Length * 2, bone + 1));
        kept[bone] = value;
    }

    public bool TryAdd(int bone, T value) { if(there.Contains(bone)) return false; Put(bone, value); return true; }
    public void Add(int bone, T value) { if(!TryAdd(bone, value)) throw new ArgumentException("there already"); }
    public bool Remove(int bone) => there.Remove(bone);
    public bool Remove(int bone, out T value) { value = there.Contains(bone) ? kept[bone] : default; return there.Remove(bone); }
    public void Clear() => there.Clear();

    public Enumerator GetEnumerator() => new(this);
    IEnumerator<KeyValuePair<int, T>> IEnumerable<KeyValuePair<int, T>>.GetEnumerator() => GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public struct Enumerator(BoneMap<T> of) : IEnumerator<KeyValuePair<int, T>> {
        private BoneSet.Enumerator bones = of.there.GetEnumerator();
        public readonly KeyValuePair<int, T> Current => new(bones.Current, of.kept[bones.Current]);
        readonly object IEnumerator.Current => Current;
        public bool MoveNext() => bones.MoveNext();
        public void Reset() => bones.Reset();
        public readonly void Dispose() { }
    }
}
