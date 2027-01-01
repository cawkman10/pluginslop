using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

namespace GrabbySlappy;

// Holding hands and being carried: asked about like everything else. Accept Once lasts till the hands part, till you're put down. Always saves your
// choice only, not theirs. Deny lets go, and they can't ask again for a little while. Each side says whom it accepts ("hk", and always: "ha"), whom it
// just said no to ("hn"), whose tick it took off ("hx") and (read only) whom it asks without a hand there yet ("hq").
internal sealed partial class Consents {
    internal const int OwnHands = 1, OwnCarry = 4;

    private readonly Dictionary<string, double> handsOnce = new(), carryOnce = new();            // (accepted once, and when it was last so)
    private readonly Dictionary<string, double> handsDenied = new(), carryDenied = new();        // (not asked again till then)
    private readonly Dictionary<string, double> handsUnticked = new();                           // (told for a while)
    private string handsAsking = string.Empty, carryAsking = string.Empty;
    private static double Now => clock.Elapsed.TotalSeconds;
    private static bool Till(Dictionary<string, double> all, string uid) => all.Count > 0 && all.TryGetValue(uid, out var till) && till > Now;

    private bool HandsAlways(string uid) => pairList.Chosen(uid, static p => p.HandsOk, static a => a.HandsOk, config.DefHandsOk);
    private bool CarryAlways(string uid) => pairList.Chosen(uid, static p => p.CarryOk, static a => a.CarryOk, config.DefCarryOk);

    internal bool HandsToldNo(string uid) => Till(handsDenied, uid);
    internal bool CarryToldNo(string uid) => Till(carryDenied, uid);
    internal bool IAcceptHands(string uid) => !HandsToldNo(uid) && (handsOnce.ContainsKey(uid) || HandsAlways(uid));
    internal bool CarryAccepted(string uid) => !CarryToldNo(uid) && (carryOnce.ContainsKey(uid) || CarryAlways(uid));
    internal bool CarryCanAsk(string uid, bool another) => !CarryToldNo(uid) && (!another || uid == carryAsking);
    /// <summary>Somebody's been let once, or is being asked about: still looked at, though there's nothing going on.</summary>
    internal bool HandsHeardOf => handsOnce.Count > 0 || handsAsking.Length > 0;
    internal bool CarryHeard => carryOnce.Count > 0 || carryAsking.Length > 0;

    /// <summary>Hands off, and not asked again for a little while.</summary>
    internal void EndHands(string uid) { handsOnce.Remove(uid); handsDenied[uid] = Now + 15; }
    internal void EndCarry(string uid) { carryOnce.Remove(uid); carryDenied[uid] = Now + 20; }

    private void ForgetTogether() {
        handsOnce.Clear(); carryOnce.Clear(); handsDenied.Clear(); carryDenied.Clear(); handsUnticked.Clear();
        (handsAsking, carryAsking) = (string.Empty, string.Empty);
    }

    /// <summary>A yes once: over when it hasn't been so for a moment - gone from sight, a little longer.</summary>
    private void KeepOnce(Dictionary<string, double> once, Func<RemotePlayer, bool> going, double still) {
        if(once.Count == 0) return;
        foreach(var (uid, at) in once) {
            var here = pairs.ByCode.TryGetValue(uid, out var remote) && remote.Owner != 0;
            if(here && going(remote!)) once[uid] = Now;
            else if(Now - at > (here ? still : 8)) once.Remove(uid);
        }
    }
    internal void KeepCarryOnce(string mine) { if(carryOnce.Count > 0) KeepOnce(carryOnce, r => r.Carry.Has(mine), 2); }
    internal void KeepHandsOnce(Func<RemotePlayer, bool> together) => KeepOnce(handsOnce, together, 2);

    private bool Answered(string id, RemotePlayer remote, string message, bool hands) {
        var name = pairs.NameOf(remote.Owner);
        var answer = ConsentPrompt(id, remote, name, message);
        if(answer == ConsentChoice.Pending) return false;
        if(answer == ConsentChoice.Deny) { if(hands) EndHands(remote.Uid); else EndCarry(remote.Uid); return true; }
        if(answer == ConsentChoice.Always) Always(remote.Uid, name, hands);
        else (hands ? handsOnce : carryOnce)[remote.Uid] = Now;
        return true;
    }

    private void Always(string uid, string name, bool hands) {
        if(config.SyncPairs.Find(p => p.Uid == uid) is { } pair) { if(hands) pair.HandsOk = true; else pair.CarryOk = true; }
        else if(pairList.AutoPrefMakeForUid(uid, name) is { } auto) {
            auto.Own = Math.Max(auto.Own, 0) | (hands ? OwnHands : OwnCarry);
            if(hands) auto.HandsOk = true; else auto.CarryOk = true;
        } else { (hands ? handsOnce : carryOnce)[uid] = Now; return; }
        around.Save();
    }

    internal void AskCarry(RemotePlayer? by) {
        carryAsking = by?.Uid ?? string.Empty;
        if(by != null && Answered("carry", by, "wants to pick you up and carry you.", false)) carryAsking = string.Empty;
    }
    /// <summary>Who asks for your hand: the one that's been asked about already, if they still do. True: they've been told no.</summary>
    internal bool AskHands(RemotePlayer? by) {
        handsAsking = by?.Uid ?? string.Empty;
        if(by == null || !Answered("hands", by, "wants to hold hands with you.", true)) return false;
        handsAsking = string.Empty;
        return HandsToldNo(by.Uid);
    }
    internal bool AskedAboutHands(string uid) => handsAsking == uid;

    /// <summary>You've taken their tick off yourself.</summary>
    private void Unticked(string uid, bool hands) {
        if(!hands) { carryOnce.Remove(uid); return; }
        handsOnce.Remove(uid);
        handsUnticked[uid] = Now + 600;
    }

    /// <summary>(Carried) not just now, whoever it is: theirs comes off on their screen too.</summary>
    internal Func<bool> HandsNotNow { private get; set; } = static () => false;

    internal void HandsState(StringBuilder text) {
        var now = !HandsNotNow();
        StringBuilder? yes = null, always = null;
        foreach(var r in pairs.All) {
            if(r.Owner == 0 || !IAcceptHands(r.Uid)) continue;
            if(now) Name(ref yes, r.Uid);
            if(HandsAlways(r.Uid)) Name(ref always, r.Uid);
        }
        Word("hk", yes); Word("ha", always);
        if(handsUnticked.Count > 0) { StringBuilder? off = null; foreach(var (uid, till) in handsUnticked) if(till < Now || HandsAlways(uid)) handsUnticked.Remove(uid); else Name(ref off, uid); Word("hx", off); }
        if(handsDenied.Count > 0) { StringBuilder? no = null; foreach(var (uid, till) in handsDenied) if(till < Now) handsDenied.Remove(uid); else Name(ref no, uid); Word("hn", no); }

        static void Name(ref StringBuilder? into, string uid) => (into == null ? into = new StringBuilder("\"") : into.Append(",\"")).Append(uid).Append('"');
        void Word(string word, StringBuilder? names) { if(names != null) text.Append(",\"").Append(word).Append("\":[").Append(names).Append(']'); }
    }

    internal static void HandsHeard(RemotePlayer remote, JsonElement d, string mine) {
        var c = remote.Hand;
        (c.AcceptsMe, c.DeniesMe, c.AsksMe) = (Lists("hk"), Lists("hn"), Lists("hq"));
        Codes("hk", c.Accepts);

        bool Lists(string word) {
            if(mine.Length == 0 || !d.Says(word, out var list) || list.ValueKind != JsonValueKind.Array) return false;
            foreach(var e in list.EnumerateArray()) if(e.ValueKind == JsonValueKind.String && e.ValueEquals(mine)) return true;
            return false;
        }
        void Codes(string word, HashSet<string> into) {
            into.Clear();
            if(!d.Says(word, out var list) || list.ValueKind != JsonValueKind.Array) return;
            foreach(var e in list.EnumerateArray()) if(into.Count < 100 && e.ValueKind == JsonValueKind.String && e.GetString() is { Length: > 0 and <= 32 } one) into.Add(one);
        }
    }
}

/// <summary>What a pair says about holding hands: a yes to you, a no, that they ask; whom else they say yes to; and whose hands theirs hold.</summary>
internal sealed class HandSide {
    public bool AcceptsMe, DeniesMe, AsksMe;
    public readonly HashSet<string> Accepts = new();
    public readonly (string To, int Side)?[] Holds = new (string, int)?[2];   // (by their hand: whose, and which of theirs)
    public int LetGo = -1;                      // (how many times they've let go of everything)
    public bool Any => Holds[0] != null || Holds[1] != null;
}
