using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace GrabbySlappy;

/// <summary>Pairs may have the full plugin, and nothing of its hugs, hand holding, carrying, leashes, kisses or 18+ side is in this one. They're told no in the
/// full plugin's own words, so that nobody's left waiting for an answer: fluids are off for everyone, always, whoever asks for something else gets a
/// no for as long as they ask and a moment longer - and so does, for any touch, a hand on the bust or the pelvis.</summary>
internal sealed class Refusals(Pairs pairs, PairRoster roster) {
    private const int Longer = 15000;   // (ms: past this a no is taken back, as the full plugin does it)
    private const int Most = 8;         // (no more names than this are read)
    // (the word a no goes in, and whether it has their code in it or their character's hash)
    private static readonly (string Word, bool Code)[] Words = [("hn", true), ("ln", true), ("cyn", false), ("kyn", false), ("udn", false), ("dpn", false), ("rtn", false)];
    private readonly Dictionary<(string Word, string Uid), long> until = new();

    internal void State(StringBuilder text) {
        text.Append(",\"nfl\":[\"*\"]");
        var now = Environment.TickCount64;
        foreach(var (word, code) in Words) {
            var count = 0;
            foreach(var ((what, uid), till) in until) {
                if(what != word || till < now || count == Most) continue;
                var name = code ? uid : pairs.ByCode.TryGetValue(uid, out var remote) && remote.Owner != 0 ? pairs.IdentOf(remote.Owner) : string.Empty;
                if(name.Length == 0) continue;
                text.Append(count++ == 0 ? $",\"{word}\":[\"" : ",\"").Append(name).Append('"');
            }
            if(count > 0) text.Append(']');
        }
    }

    /// <summary>What a pair asks you for, out of their state.</summary>
    internal void Receive(RemotePlayer remote, JsonElement d, PeopleHands touches) {
        var mine = Presence.MyIdent();
        if(mine.Length == 0) return;
        Asks("hn", Any(d, "hq", roster.Uid) || HandHeld(d, mine));
        // (a hand of theirs where none goes here: told no for as long as it's there, and a moment longer, for them to hear it. Anywhere else's fine again then)
        if(touches.Oversteps(d, mine)) overstepped[remote.Uid] = long.MaxValue;
        else if(overstepped.TryGetValue(remote.Uid, out var till)) {
            if(till == long.MaxValue) overstepped[remote.Uid] = Environment.TickCount64 + After;
            else if(till < Environment.TickCount64) overstepped.Remove(remote.Uid);
        }
        Asks("ln", To(d, "ll", mine));
        Asks("cyn", First(d, "cys", mine));
        Asks("kyn", At(d, "ks", 0, mine));
        Asks("udn", At(d, "ud", 1, mine));
        Asks("dpn", At(d, "dp", 0, mine) || First(d, "dpm", mine));
        Asks("rtn", At(d, "rtr", 0, mine));

        void Asks(string word, bool asking) {
            var key = (word, remote.Uid);
            if(asking) until[key] = long.MaxValue;
            else if(until.TryGetValue(key, out var till) && till == long.MaxValue) until[key] = Environment.TickCount64 + Longer;
        }
    }

    /// <summary>They've had a hand on you where nobody's goes: told no till it's gone from there.</summary>
    internal bool Overstepped(string uid) => overstepped.TryGetValue(uid, out var till) && till > Environment.TickCount64;
    private readonly Dictionary<string, long> overstepped = new();
    private const int After = 1200;

    /// <summary>A hand holding yours.</summary>
    private static bool HandHeld(JsonElement d, string mine) => List(d, "h") is { } list && list.EnumerateArray().Any(e => e.ValueKind == JsonValueKind.Object && e.TryGetProperty("to", out var to) && Is(to, mine) &&
        Int(e, "z", -1) is var zone && (uint)zone < (uint)ZoneDef.All.Length && ZoneDef.All[zone].Kind == ZoneKind.Hand);

    internal void Forget(string uid) { overstepped.Remove(uid); foreach(var (word, _) in Words) until.Remove((word, uid)); }
    internal void Clear() { until.Clear(); overstepped.Clear(); }

    private static bool Is(JsonElement one, string who) => one.ValueKind == JsonValueKind.String && who.Length > 0 && one.ValueEquals(who);
    private static JsonElement? List(JsonElement d, string word) => d.TryGetProperty(word, out var list) && list.ValueKind == JsonValueKind.Array ? list : null;
    /// <summary>["who", ...]</summary>
    private static bool Any(JsonElement d, string word, string who) => List(d, word) is { } list && list.EnumerateArray().Any(e => Is(e, who));
    /// <summary>[..., "who", ...] with it in that place.</summary>
    private static bool At(JsonElement d, string word, int place, string who) => List(d, word) is { } list && list.GetArrayLength() > place && Is(list[place], who);
    /// <summary>[["who", ...], ...]</summary>
    private static bool First(JsonElement d, string word, string who) => List(d, word) is { } list && list.EnumerateArray().Any(e => e.ValueKind == JsonValueKind.Array && e.GetArrayLength() > 0 && Is(e[0], who));
    /// <summary>[{"to":"who", ...}, ...]</summary>
    private static bool To(JsonElement d, string word, string who) => List(d, word) is { } list && list.EnumerateArray().Any(e => e.ValueKind == JsonValueKind.Object && e.TryGetProperty("to", out var to) && Is(to, who));
}
