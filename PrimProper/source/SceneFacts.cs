using System;
using System.Collections.Generic;
using System.Numerics;
using OralSet = (bool Bob, float BobSpeed, float BobFrom, float BobTo, bool Lick, float LickSpeed, float LickLength, bool Tongue, float LickVolume);

namespace GrabbySlappy;

// What else is a fact of the frame (Scene.cs), beside the DPS (DpsLinks.cs). No game in here (tests/Scene).

/// <summary>Whose legs are held for a kiss, a mouth or a grab, and how. Asked while the bones are posed: as it is then, not as it was when the frame
/// began.</summary>
internal readonly struct PosedLegs(Dictionary<nint, KissStance> all) {
    internal int Count => all.Count;
    internal bool Has(nint who) => all.ContainsKey(who);
    /// <summary>For reading only. Null: the game has their legs.</summary>
    internal KissStance? Of(nint who) => all.GetValueOrDefault(who);
}

/// <summary>Whom the hands have posed in this frame, and which bones of theirs. Asked while the bones are posed, as PosedLegs: whoever asks before the
/// hands' turn has the last frame's.</summary>
internal readonly struct PosedHands(Dictionary<nint, BoneSet> all) {
    internal Dictionary<nint, BoneSet>.KeyCollection Who => all.Keys;
    internal bool Has(nint who) => all.ContainsKey(who);
    internal bool Has(nint who, int bone) => all.TryGetValue(who, out var bones) && bones.Contains(bone);
}

/// <summary>A hand stroking a shaft, or fingering: whose shaft or hole, whose hand, which (as a DPS's).</summary>
internal readonly record struct Stroke(nint From, nint On, int Which, bool Finger) {
}

/// <summary>Every hand stroking or fingering now: the DPS here, and pairs' strokes this game wasn't told a DPS of. Moans and faces go by it.</summary>
internal sealed class Strokes : Fact<Stroke> {
    internal static readonly Strokes None = new([]);
    private Strokes(Stroke[] all) : base(all) { }
}

/// <summary>A kiss: on which point of their skin (below 0: their lips), how the head's turned about on it, which lot of sounds.</summary>
internal readonly record struct KissLink(nint Kisser, nint Target, int Vertex, Vector2 Tilt, int Sounds) {
    internal const int Lips = -2;
}

/// <summary>Every kiss going.</summary>
internal sealed class Kisses : Fact<KissLink> {
    internal static readonly Kisses None = new([]);
    private Kisses(KissLink[] all) : base(all) { }
}

/// <summary>A mouth (<paramref name="On"/>'s) that bobs on somebody or licks them, as its owner has it set.</summary>
internal readonly record struct OralLink(nint From, nint On, bool Lick, DpsHole MouthHole, OralSet Set);

/// <summary>Every mouth that moves in a DPS. One that's told to keep still isn't in it.</summary>
internal sealed class Mouths : Fact<OralLink> {
    internal static readonly Mouths None = new([]);
    private Mouths(OralLink[] all) : base(all) { }

    /// <summary>In one, on either side.</summary>
    internal bool Has(nint who) {
        foreach(var o in All) if(o.On == who || o.From == who) return true;
        return false;
    }

    /// <summary>Theirs is the mouth.</summary>
    internal bool By(nint who) {
        foreach(var o in All) if(o.On == who) return true;
        return false;
    }
}

/// <summary>Everybody carried, whoever's carried by somebody else in it after them.</summary>
internal sealed class Carries : Fact<CarryPair> {
    internal static readonly Carries None = new([]);
    private Carries(CarryPair[] all) : base(all) { }
    internal static Carries Of(Carries was, List<CarryPair>? now) => was.Same(now) ? was : now is { Count: > 0 } ? new(now.ToArray()) : None;

    /// <summary>That arm of theirs is the carry's: it holds somebody, or hangs on whoever carries them (sat or stood on the shoulders, it's their own).</summary>
    internal bool Takes(nint who, int side) {
        foreach(var c in All) if(c.Weight > .001f && (c.Carrier == who && CarryData.Holds(c.Kind, side) || c.Carried == who && c.Kind is not (CarryData.Astride or CarryData.StandOn))) return true;
        return false;
    }

    /// <summary>...and it has begun to move them.</summary>
    internal bool Moves(nint who) {
        foreach(var c in All) if(c.Weight > .001f && (c.Carrier == who || c.Carried == who)) return true;
        return false;
    }
}
