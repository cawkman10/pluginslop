using System;

namespace GrabbySlappy;

internal sealed partial class Consents {
    internal record struct PairChoices {
        public Settings.EmotePolicy? PairEmotes;
        public bool? Muted;
        public bool Paused, Throws, Touch, Hands, Carry;
    }

    internal PairChoices ReadChoices(SyncPair? pair, AutoPairPref? pref) => new() {
        PairEmotes = pair != null ? pair.PairEmotes : pref?.PairEmotes,
        Paused = pair?.Paused ?? pref?.Paused ?? false,
        Throws = pair?.Throws ?? pref?.Throws ?? config.DefThrows,
        Touch = pair?.TouchOk ?? pref?.TouchOk ?? config.DefTouchOk,
        Hands = pair?.HandsOk ?? pref?.HandsOk ?? config.DefHandsOk,
        Carry = pair?.CarryOk ?? pref?.CarryOk ?? config.DefCarryOk,
    };

    /// <summary>For an auto pair, return the saved choices so sync can pause the same pair. What's shown may be a copy for a new code.</summary>
    internal AutoPairPref? SetPermissions(SyncPair? pair, string ident, string name, PairChoices value) {
        if(pair != null) {
            pair.PairEmotes = value.PairEmotes;
            pair.Throws = value.Throws;
            pair.TouchOk = value.Touch;
            if(pair.HandsOk && !value.Hands) Unticked(pair.Uid, true);
            if(pair.CarryOk && !value.Carry) Unticked(pair.Uid, false);
            (pair.HandsOk, pair.CarryOk) = (value.Hands, value.Carry);
            SaidPermissions(APair(pair.Uid), value);
            return null;
        }
        var pref = pairList.AutoPrefMake(ident, name);
        // (what you've changed here is theirs from now on, whatever the Permissions page says later)
        pref.Own = Math.Max(pref.Own, 0) | (pref.Throws != value.Throws ? OwnThrows : 0) | (pref.TouchOk != value.Touch ? OwnTouch : 0) |
            (pref.HandsOk != value.Hands ? OwnHands : 0) | (pref.CarryOk != value.Carry ? OwnCarry : 0);
        pref.PairEmotes = value.PairEmotes;
        pref.Throws = value.Throws;
        pref.TouchOk = value.Touch;
        if(pref.Uid is { Length: > 0 } uid) { if(pref.HandsOk && !value.Hands) Unticked(uid, true); if(pref.CarryOk && !value.Carry) Unticked(uid, false); }
        (pref.HandsOk, pref.CarryOk) = (value.Hands, value.Carry);
        SaidPermissions(new("an auto-pair", "an auto-pair"), value);
        return pref;
    }

    private static void SaidPermissions(Someone who, PairChoices v) => Log.Act("consent", $"{who} permissions: touch {v.Touch}, throws {v.Throws}, hands {v.Hands}, carry {v.Carry}, pair emotes {(int?)v.PairEmotes ?? -1}");
}
