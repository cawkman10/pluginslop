namespace GrabbySlappy;

/// <summary>One DPS going: whose (<paramref name="From"/>: the shaft's - or whoever's touched by that hand, licked by that mouth) into whose spot
/// (<paramref name="On"/>: the hand's, the mouth's owner).</summary>
/// <param name="Which">The spot, by the numbers below. They're sent and saved: never others.</param>
/// <param name="Anal">A mouth or a hand that's on the butthole.</param>
/// <param name="Finger">A posed hand said to finger, whatever the body has.</param>
internal readonly record struct DpsLink(nint From, nint On, int Which, DpsHole Hole, bool Anal = false, bool Finger = false) {
    internal const int LeftHand = 3, RightHand = 4, Tits = 5;

    internal bool ByHand => Hand(Which);
    internal static bool Hand(int which) => which is LeftHand or RightHand;
    internal bool Has(nint who) => From == who || On == who;
    internal void Deconstruct(out nint from, out nint on, out int which, out DpsHole hole) => (from, on, which, hole) = (From, On, Which, Hole);
}

/// <summary>Every DPS going, and what's asked of them. Never changed once made: made anew by UpdateDps (Dps.cs) when one has, kept by nobody past
/// its frame. No game in here (tests/Scene).</summary>
internal sealed class DpsLinks : Fact<DpsLink> {
    internal static readonly DpsLinks None = new([]);
    private DpsLinks(DpsLink[] all) : base(all) { }

    /// <summary>In one, on either side.</summary>
    /// <param name="hands">One into a hand too.</param>
    internal bool Has(nint who, bool hands = true) {
        foreach(var d in All) if(d.Has(who) && (hands || !d.ByHand)) return true;
        return false;
    }

    /// <summary>Something's in that spot of theirs (a hand: theirs is on somebody).</summary>
    internal bool Takes(nint who, int which) {
        foreach(var d in All) if(d.On == who && d.Which == which) return true;
        return false;
    }
}
