using System;
using System.Collections.Generic;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace GrabbySlappy;

/// <summary>A few arrays taken in turn: what was given out the last few times is left as it is (last frame's is still
/// read while this frame's is written), an older one is written over. The count changed: new ones.</summary>
internal sealed class Turns<T> {
    private readonly T[]?[] kept = new T[]?[4];
    private int at;
    public T[] Next(int length) {
        at = (at + 1) % kept.Length;
        return kept[at] is { } had && had.Length == length ? had : kept[at] = new T[length];
    }
}
