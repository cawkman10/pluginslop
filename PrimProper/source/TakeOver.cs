using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GrabbySlappy;

/// <summary>The original's settings as it last saved them, in place of yours here: asked for with a button, any time after the first start
/// (that one's CarryOver). Its own files are only read. Yours, as they were, stay beside them in a file of their own.</summary>
internal sealed class TakeOver(Settings mine, string path, string folder, Func<bool> allowed, Action<IReadOnlyList<string>> paired, Action taken) {
    // (who you are to the sync server and who's known by which code; what of the game's is still to be put back; what's owed; and what's only about this one)
    private static readonly HashSet<string> Kept = [
        nameof(Settings.Enabled), nameof(Settings.SyncKey), nameof(Settings.SyncPairs), nameof(Settings.SyncOwner), nameof(Settings.CharacterSyncs), nameof(Settings.CodePins),
        nameof(Settings.SyncServer), nameof(Settings.DevKey), nameof(Settings.LegacyWasOn), nameof(Settings.LegacyWasOnOf), nameof(Settings.CameraFollowWas), nameof(Settings.RpCardOwed),
        nameof(Settings.IntroSeen), nameof(Settings.SettingsPage), nameof(Settings.RpFedAsks),
    ];

    private string Theirs => Path.Combine(Path.GetDirectoryName(path)!, Entry.OriginalInternalName + ".json");
    /// <summary>It has been used on this computer.</summary>
    internal bool There => File.Exists(Theirs);

    /// <summary>(The game's thread) What to say of it.</summary>
    internal (bool Done, string Says) Take() {
        if(!allowed()) return (false, "Not in GPose. Try again after leaving it.");
        Settings? its;
        JObject named;
        try {
            var text = File.ReadAllText(Theirs);
            its = JsonConvert.DeserializeObject<Settings>(text, SettingsStore.Reads);
            named = JObject.Parse(text);
            if(its == null) return (false, "Slappy & Grabby's settings are empty. Nothing was changed.");
            SettingsStore.Write(path + ".before", SettingsStore.TextOf(mine));
        } catch(Exception ex) {
            Log.Warning($"[settings] the original's couldn't be read: {ex.GetType().Name}");   // (not what it says: there could be something of yours in it)
            return (false, "Slappy & Grabby's settings couldn't be read. Nothing was changed.");
        }
        CarryOver.Fits(its);
        if(its.RpFed == 1) its.RpFed = mine.RpFed;   // ("just let them": here you're asked till you say otherwise)
        // (only what it has saved: what's only here stays as it is)
        foreach(var field in typeof(Settings).GetFields(BindingFlags.Instance | BindingFlags.Public))
            if(!field.IsInitOnly && !Kept.Contains(field.Name) && named.ContainsKey(field.Name)) field.SetValue(mine, field.GetValue(its));
        mine.QuickBar = (mine.QuickBar ?? new()).Tidy();
        var (same, fresh) = Pairs(its);
        taken();
        if(fresh.Count > 0) paired(fresh);
        return (true, "Settings copied." + (!same ? " Your pairs here stay as they are." : fresh.Count > 0 ? $" {fresh.Count} {(fresh.Count == 1 ? "pair" : "pairs")} added." : string.Empty));
    }

    /// <summary>This character's pairs there: what you've set for each, and those you haven't got here. Only with the same sync code on both - under another
    /// one they don't know you. Nobody's taken off.</summary>
    private (bool Same, List<string> Fresh) Pairs(Settings its) {
        var fresh = new List<string>();
        if(mine.SyncOwner == 0 || mine.SyncKey.Length == 0 || Character(its) is not { } there || there.Key != mine.SyncKey) return (false, fresh);
        foreach(var pair in there.Pairs ?? []) {
            if(!SyncCodes.ValidSyncUid(pair.Uid)) continue;
            if(mine.SyncPairs.Find(p => p.Uid == pair.Uid) is { } here) {
                // (paused or not stays: that's told to the server)
                pair.Paused = here.Paused;
                foreach(var field in typeof(SyncPair).GetFields(BindingFlags.Instance | BindingFlags.Public)) field.SetValue(here, field.GetValue(pair));
            } else if(mine.SyncPairs.Count < 200) { mine.SyncPairs.Add(pair); fresh.Add(pair.Uid); }
        }
        return (true, fresh);
    }

    // (its own file goes first, as in the original: Sync.cs)
    private CharacterSync? Character(Settings its) {
        try {
            var own = Path.Combine(folder, "sync", mine.SyncOwner + ".json");
            if(File.Exists(own) && System.Text.Json.JsonSerializer.Deserialize<CharacterSync>(File.ReadAllText(own), SyncCodes.SyncFileJson) is { Key.Length: > 0 } said) return said;
        } catch(Exception ex) { Log.Warning($"[settings] the original's sync file couldn't be read: {ex.GetType().Name}"); return null; }
        return its.SyncOwner == mine.SyncOwner ? new() { Key = its.SyncKey, Pairs = its.SyncPairs } : its.CharacterSyncs.GetValueOrDefault(mine.SyncOwner.ToString());
    }
}
