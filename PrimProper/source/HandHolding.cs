using System;
using System.Collections.Generic;
using System.Numerics;
using Ape.Posing;

namespace GrabbySlappy;

internal sealed partial class Holds {

    // ---------------------------------------------------------------- the held hand's arm

    private readonly Dictionary<nint, HandSlots> partners = ByAddress.Map<HandSlots>();
    internal void ClearPartners() => partners.Clear();

    /// <summary>(The bone update, before the hands) a hand on someone gone from the game - out of range, teleported, an
    /// actor deleted - dropped at once: yours, a pair's (even letting go), GPose's, and the arm of one held - and a pair's
    /// leashes, on someone gone or their own, with them. The UI pass lets go of them only after this frame's hands, and
    /// reading a gone character's skeleton crashed the game. Copies of someone, the leash stand-ins and the test toy go by
    /// the same: there as long as the game has them (Presence), or a loose one's drawn.</summary>
    internal void DropGoneHolds() {
        var hands = ActingNow.Hands;
        if(hands[0] == null && hands[1] == null && gposeHands.Count == 0 && partners.Count == 0 && pairs.All.Count == 0) return;
        bool Gone(nint actor) => actor != 0 && !Presence.Has(actor);
        for(var s = 0; s < hands.Length; s++)
            if(hands[s] is { } mine && Gone(mine.Actor)) {
                partners.Remove(mine.Actor);
                stopLeading(mine.Actor);
                hands.Drop(s);
            }
        void Drop(HandSlots set) { for(var s = 0; s < set.Length; s++) if(set[s] is { } h && Gone(h.Actor)) set.Drop(s); }
        foreach(var remote in pairs.All) {
            if(Gone(remote.Owner)) { remote.ClearOwner(); continue; }
            Drop(remote.Hands);
            var lost = false;
            foreach(var line in remote.Leashes.LeashLines) lost |= Gone(line.Actor);
            if(lost) remote.Leashes.LeashLines = remote.Leashes.LeashLines.FindAll(static line => line.Actor == 0 || Presence.Has(line.Actor));
        }
        foreach(var set in gposeHands.Values) Drop(set);
        using var lent3 = Spare.List(partners.Keys, out var now3);
        foreach(var who in now3)
            if(Gone(who)) partners.Remove(who);
            else Drop(partners[who]);
    }
}
