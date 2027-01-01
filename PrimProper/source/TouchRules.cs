using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace GrabbySlappy;

/// <summary>What may land on whom without a question: hands - never where none goes (TouchSpots.cs) - and what's thrown. Yours for each pair and theirs for you.</summary>
internal sealed class TouchRules(Settings config, Pairs pairs, PairList pairList) {
    /// <summary>Whether a pair's had a hand on you where nobody's goes, a while ago at most.</summary>
    internal Func<string, bool> Overstepped { private get; set; } = static _ => false;

    /// <summary>This pair's grabs and slaps on you are taken (their Touch tick - on unless you took it off).</summary>
    internal bool PairTouchAllowed(string uid) => pairList.Chosen(uid, static p => p.TouchOk, static a => a.TouchOk, config.DefTouchOk) && !Overstepped(uid);
    /// <summary>Their Touch tick off for you: your hands and slaps don't land on them at all.</summary>
    internal bool TouchRefused(nint actor) => pairs.For(pairs.PairOfCopy(actor) is var r and not 0 ? r : actor) is { } theirs && Presence.MyIdent() is { Length: > 0 } mine && theirs.Consent.Refuses(mine);
    /// <summary>What this pair throws may hit you.</summary>
    internal bool PairThrowsAllowed(string uid) => pairList.Chosen(uid, static p => p.Throws, static a => a.Throws, config.DefThrows);
    /// <summary>What you throw isn't to hit them.</summary>
    internal bool ThrowsRefused(nint actor) => pairs.For(pairs.PairOfCopy(actor) is var r and not 0 ? r : actor) is { } theirs && Presence.MyIdent() is { Length: > 0 } mine && theirs.Consent.RefusesThrows(mine);

    /// <summary>"tx": whose hands aren't to land on you ("*": everyone's, but those in "txo" - when that's the shorter list), nothing if there's nobody.
    /// "ntw": whose throws don't hit you, the same way. Always said: without it an original goes by "tx".</summary>
    internal void State(StringBuilder text) {
        Refused(text, "tx", PairTouchAllowed, always: false);
        Refused(text, "ntw", PairThrowsAllowed, always: true);
    }

    private void Refused(StringBuilder text, string word, Func<string, bool> allowed, bool always) {
        // (nearly always nobody is: then there's nobody to be named)
        var any = false;
        foreach(var remote in pairs.All) if(any = remote.Owner != 0 && !allowed(remote.Uid)) break;
        if(!any) { if(always) text.Append(",\"").Append(word).Append("\":[]"); return; }
        List<string>? no = null, yes = null;
        foreach(var remote in pairs.All) {
            if(remote.Owner == 0 || pairs.IdentOf(remote.Owner) is not { Length: > 0 } ident) continue;
            if(allowed(remote.Uid)) (yes ??= new()).Add(ident); else (no ??= new()).Add(ident);
        }
        static string List(IEnumerable<string> names) => string.Join(',', names.Select(i => $"\"{i}\""));
        no?.Sort(string.CompareOrdinal);
        if(no == null) { if(always) text.Append(",\"").Append(word).Append("\":[]"); }
        else if(no.Count <= 16 || no.Count <= (yes?.Count ?? 0) + 16) text.Append(",\"").Append(word).Append("\":[").Append(List(no.Take(TouchNames))).Append(']');
        else {
            yes?.Sort(string.CompareOrdinal);
            text.Append(",\"").Append(word).Append("\":[").Append(List(no.Take(15).Append("*"))).Append(']');
            if(yes != null) text.Append(",\"").Append(word).Append("o\":[").Append(List(yes.Take(TouchNames))).Append(']');
        }
    }
    private const int TouchNames = 120;

    internal void ReceiveTouch(RemotePlayer remote, JsonElement d) {
        static void Names(JsonElement d, string name, HashSet<string> into) {
            into.Clear();
            if(!d.Says(name, out var list) || list.ValueKind != JsonValueKind.Array) return;
            foreach(var one in list.EnumerateArray())
                if(one.ValueKind == JsonValueKind.String && one.GetString() is { Length: > 0 and <= 96 } who && into.Count < TouchNames) into.Add(who);
        }
        Names(d, "tx", remote.Consent.TouchDenies);
        Names(d, "txo", remote.Consent.TouchAllows);   // (an older version's throws go by it)
        remote.Consent.Throws = Own(d, "ntw");
        static RefusedBy? Own(JsonElement d, string word) {
            if(!d.Says(word, out var list) || list.ValueKind != JsonValueKind.Array) return null;
            var said = new RefusedBy(new(), new());
            Names(d, word, said.Denies);
            Names(d, word + "o", said.Allows);
            return said;
        }
    }
}
