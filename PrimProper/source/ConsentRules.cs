using System;
using System.Collections.Generic;

namespace GrabbySlappy;

// What every yes and no goes by: one question at a time, an invitation to a fight, whom nothing thrown lands on.
internal sealed partial class Consents {
    internal sealed record Participants(Pairs Pairs, PairRoster Roster, DevKey DevKey, Names Names, Func<nint, bool> LocalOne, Action Save);

    private readonly Settings config;
    private readonly Pairs pairs;
    private readonly PairRoster roster;
    private readonly PairList pairList;
    private readonly Participants around;
    private readonly TouchRules touch;

    /// <summary>What may land on whom without a question.</summary>
    internal TouchRules Touch => touch;

    internal Consents(Settings config, Pairs pairs, PairRoster roster, PairList pairList, Participants around) {
        this.config = config;
        this.pairs = pairs;
        this.roster = roster;
        this.pairList = pairList;
        this.around = around;
        touch = new TouchRules(config, pairs, pairList);
    }

    // ---------------------------------------------------------------- one question at a time

    private sealed class ConsentWait {
        public string Id = string.Empty, Uid = string.Empty, Message = string.Empty;
        public int Token;
        public double Seen, ShownAt = -1;
        public bool Heard;   // (its sound's been played)
    }
    // (over by themselves after a while: before those that wait as long as it takes)
    private static bool ConsentTimed(string id) => id is "fight" or "duo";
    private readonly List<ConsentWait> consentLine = new();
    private const double ConsentStill = 0.45;   // (s: a question's buttons count once it's been up this long - not a click meant for the one before)
    private const double ConsentTurnFor = 12;   // (s: unanswered this long with others waiting - it goes to the end of the line)
    private const double ConsentGone = 0.3;     // (s: not asked any more)

    /// <summary>Whether it's this question's turn - whoever asks it asks every frame. Armed: its buttons count.</summary>
    private bool ConsentTurn(string id, string uid, string message, int token, out bool armed) {
        var now = clock.Elapsed.TotalSeconds;
        consentLine.RemoveAll(w => now - w.Seen > ConsentGone);
        var mine = consentLine.Find(w => w.Id == id && w.Uid == uid && w.Message == message && w.Token == token);
        if(mine == null) {
            var at = consentLine.Count;
            if(ConsentTimed(id)) for(at = Math.Min(1, at); at < consentLine.Count && ConsentTimed(consentLine[at].Id);) at++;   // (after the one that's up)
            consentLine.Insert(at, mine = new ConsentWait { Id = id, Uid = uid, Message = message, Token = token });
        }
        mine.Seen = now;
        var first = consentLine[0];
        if(first.ShownAt >= 0 && consentLine.Count > 1 && now - first.ShownAt > ConsentTurnFor) {
            consentLine.RemoveAt(0);
            first.ShownAt = -1;
            consentLine.Add(first);
            first = consentLine[0];
        }
        armed = false;
        if(first != mine) return false;
        if(mine.ShownAt < 0) mine.ShownAt = now;
        armed = now - mine.ShownAt >= ConsentStill;
        return true;
    }

    /// <summary>A pair's gone.</summary>
    internal void DropConsent(string uid) { if(fightAsking == uid) EndFightAsk(); }

    /// <summary>(Turned off, logged out) every question gone.</summary>
    internal void ConsentsForget() {
        consentLine.Clear();
        fightDenied.Clear();
        ForgetTogether();
        EndFightAsk();
    }

    // ---------------------------------------------------------------- a fight

    private string fightAsking = string.Empty;
    private double fightAskedAt;
    private readonly Dictionary<string, DateTime> fightDenied = new();

    internal bool FightAsked => fightAsking.Length > 0;
    internal bool FightToldNo(string uid) => fightDenied.TryGetValue(uid, out var until) && until > DateTime.UtcNow;

    internal void DenyFight(string uid) {
        var now = DateTime.UtcNow;
        foreach(var (told, till) in fightDenied) if(till <= now) fightDenied.Remove(told);
        fightDenied[uid] = now.AddSeconds(15);
    }

    internal void AskFight(RemotePlayer remote, double now) {
        if(!FightAsked) (fightAsking, fightAskedAt) = (remote.Uid, now);
        else if(fightAsking != remote.Uid) remote.Fight.InvitedAt = now;
    }

    internal RemotePlayer? FightInvitation(double now) {
        if(!FightAsked) return null;
        if(!pairs.ByCode.TryGetValue(fightAsking, out var remote) || remote.Owner == 0 || now - fightAskedAt > 30 || !remote.Fight.In) {
            EndFightAsk();
            return null;
        }
        return remote;
    }

    internal void EndFightAsk() => fightAsking = string.Empty;

    // ---------------------------------------------------------------- an auto pair's choices, and the defaults

    internal const int OwnTouch = 64, OwnThrows = 128;   // (as the full plugin's settings have them: they can be brought over)

    /// <summary>(As it loads, with every save) what you haven't set for an auto pair yourself goes by the Permissions page - as it is now, not as it was
    /// when they were written down.</summary>
    internal void AutoPrefsFollow() {
        var c = config;
        c.DefThrows = c.DefThrows;
        foreach(var p in c.SyncPairs) p.Throws = p.Throws;
        foreach(var p in c.AutoPairPrefs) {
            if(p.Own < 0) p.Own = (p.HandsOk != c.DefHandsOk ? OwnHands : 0) | (p.CarryOk != c.DefCarryOk ? OwnCarry : 0) | (p.Throws != c.DefThrows ? OwnThrows : 0) | (p.TouchOk != c.DefTouchOk ? OwnTouch : 0);
            if((p.Own & OwnTouch) != 0 && p.ThrowOk == null) p.Own |= OwnThrows;
            p.Throws = (p.Own & OwnThrows) == 0 ? c.DefThrows : p.Throws;
            if((p.Own & OwnTouch) == 0) p.TouchOk = c.DefTouchOk;
            if((p.Own & OwnHands) == 0) p.HandsOk = c.DefHandsOk;
            if((p.Own & OwnCarry) == 0) p.CarryOk = c.DefCarryOk;
        }
    }

    private string KnownIdentOf(string uid) {
        if(roster.Peers.TryGetValue(uid, out var peer) && peer.Ident.Length > 0) return peer.Ident;
        foreach(var (ident, pin) in config.CodePins) if(pin.Uid == uid && (DateTime.UtcNow - pin.Seen).TotalDays < KnownCodes.PinDays) return ident;
        return string.Empty;
    }

    /// <summary>(Added by their code, an auto pair till now) what you'd set for them goes along.</summary>
    internal void TakeAutoChoices(SyncPair pair) {
        if(pairList.AutoPrefFor(KnownIdentOf(pair.Uid)) is not { } pref) return;
        var had = pairList.AutoPrefAs(pref, pair.Uid);
        (pair.Throws, pair.TouchOk, pair.PairEmotes, pair.HandsOk, pair.CarryOk) = (had.Throws, had.TouchOk, had.PairEmotes, had.HandsOk, had.CarryOk);
    }

    /// <summary>(Taken off the list) with another sync plugin still syncing them they're an auto pair from here on, who gets what everyone gets: what
    /// you'd refused them, and having paused them, stays.</summary>
    internal void LeaveRefusals(SyncPair pair) {
        var c = config;
        if(pairList.AutoPrefFor(KnownIdentOf(pair.Uid)) is { } before) {
            before.Throws &= pair.Throws;
            before.TouchOk &= pair.TouchOk;
            before.HandsOk &= pair.HandsOk;
            before.CarryOk &= pair.CarryOk;
            if(before.PairEmotes == Settings.EmotePolicy.Allow) before.PairEmotes = pair.PairEmotes;
        }
        bool noThrows = !pair.Throws && c.DefThrows, noTouch = !pair.TouchOk && c.DefTouchOk, noHands = !pair.HandsOk && c.DefHandsOk, noCarry = !pair.CarryOk && c.DefCarryOk;
        if(!noThrows && !noTouch && !noHands && !noCarry && !pair.Paused && pair.PairEmotes != Settings.EmotePolicy.Deny) return;
        if(KnownIdentOf(pair.Uid) is not { Length: > 0 } ident) return;
        var pref = pairList.AutoPrefMake(ident, pairs.ByIdent.TryGetValue(ident, out var who) && who != 0 ? pairs.NameOf(who) : pair.Note);
        pref.Paused |= pair.Paused;
        if(noThrows) { pref.Own |= OwnThrows; pref.Throws = false; }
        if(noTouch) { pref.Own |= OwnTouch; pref.TouchOk = false; }
        if(noHands) { pref.Own |= OwnHands; pref.HandsOk = false; }
        if(noCarry) { pref.Own |= OwnCarry; pref.CarryOk = false; }
        if(pair.PairEmotes == Settings.EmotePolicy.Deny) pref.PairEmotes = pair.PairEmotes;
    }
}
