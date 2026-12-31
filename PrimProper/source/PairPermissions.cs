using System;

namespace GrabbySlappy;

internal sealed partial class Consents {
    internal record struct PairChoices {
        public Settings.EmotePolicy? PairEmotes;
        public bool? Muted;
        public bool Paused, Throws, Touch;
    }

    internal PairChoices ReadChoices(SyncPair? pair, AutoPairPref? pref) => new() {
        PairEmotes = pair != null ? pair.PairEmotes : pref?.PairEmotes,
        Paused = pair?.Paused ?? pref?.Paused ?? false,
        Throws = pair?.Throws ?? pref?.Throws ?? config.DefThrows,
        Touch = pair?.TouchOk ?? pref?.TouchOk ?? config.DefTouchOk,
    };

    /// <summary>For an auto pair, return the saved choices so sync can pause the same pair. What's shown may be a copy for a new code.</summary>
    internal AutoPairPref? SetPermissions(SyncPair? pair, string ident, string name, PairChoices value) {
        if(pair != null) {
            pair.PairEmotes = value.PairEmotes;
            pair.Throws = value.Throws;
            pair.TouchOk = value.Touch;
            SaidPermissions(APair(pair.Uid), value);
            return null;
        }
        var pref = pairList.AutoPrefMake(ident, name);
        // (what you've changed here is theirs from now on, whatever the Permissions page says later)
        pref.Own = Math.Max(pref.Own, 0) | (pref.Throws != value.Throws ? OwnThrows : 0) | (pref.TouchOk != value.Touch ? OwnTouch : 0);
        pref.PairEmotes = value.PairEmotes;
        pref.Throws = value.Throws;
        pref.TouchOk = value.Touch;
        SaidPermissions(new("an auto-pair", "an auto-pair"), value);
        return pref;
    }

    private static void SaidPermissions(Someone who, PairChoices v) => Log.Act("consent", $"{who} permissions: touch {v.Touch}, throws {v.Throws}, pair emotes {(int?)v.PairEmotes ?? -1}");
}
