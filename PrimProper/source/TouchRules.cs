using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace GrabbySlappy;

/// <summary>What may land on whom without a question: here only what's thrown. Yours for each pair and theirs for you.</summary>
internal sealed class TouchRules(Settings config, Pairs pairs, PairList pairList) {
    /// <summary>What this pair throws may hit you.</summary>
    internal bool PairThrowsAllowed(string uid) => pairList.Chosen(uid, static p => p.Throws, static a => a.Throws, config.DefThrows);
    /// <summary>What you throw isn't to hit them.</summary>
    internal bool ThrowsRefused(nint actor) => pairs.For(pairs.PairOfCopy(actor) is var r and not 0 ? r : actor) is { } theirs && Presence.MyIdent() is { Length: > 0 } mine && theirs.Consent.RefusesThrows(mine);

    /// <summary>"ntw": whose throws don't hit you ("*": everyone's, but those in "ntwo" - when that's the shorter list). Always said: without it an
    /// original goes by "tx", and that's a no to everybody here (Refusals.cs).</summary>
    internal void State(StringBuilder text) {
        List<string>? no = null, yes = null;
        foreach(var remote in pairs.All) {
            if(remote.Owner == 0 || pairs.IdentOf(remote.Owner) is not { Length: > 0 } ident) continue;
            if(PairThrowsAllowed(remote.Uid)) (yes ??= new()).Add(ident); else (no ??= new()).Add(ident);
        }
        static string List(IEnumerable<string> names) => string.Join(',', names.Select(i => $"\"{i}\""));
        no?.Sort(string.CompareOrdinal);
        if(no == null) text.Append(",\"ntw\":[]");
        else if(no.Count <= 16 || no.Count <= (yes?.Count ?? 0) + 16) text.Append(",\"ntw\":[").Append(List(no.Take(TouchNames))).Append(']');
        else {
            yes?.Sort(string.CompareOrdinal);
            text.Append(",\"ntw\":[").Append(List(no.Take(15).Append("*"))).Append(']');
            if(yes != null) text.Append(",\"ntwo\":[").Append(List(yes.Take(TouchNames))).Append(']');
        }
    }
    private const int TouchNames = 120;

    internal void ReceiveTouch(RemotePlayer remote, JsonElement d) {
        static void Names(JsonElement d, string name, HashSet<string> into) {
            into.Clear();
            if(!d.TryGetProperty(name, out var list) || list.ValueKind != JsonValueKind.Array) return;
            foreach(var one in list.EnumerateArray())
                if(one.ValueKind == JsonValueKind.String && one.GetString() is { Length: > 0 and <= 96 } who && into.Count < TouchNames) into.Add(who);
        }
        Names(d, "tx", remote.Consent.TouchDenies);
        Names(d, "txo", remote.Consent.TouchAllows);   // (an older version's throws go by it)
        remote.Consent.Throws = Own(d, "ntw");
        static RefusedBy? Own(JsonElement d, string word) {
            if(!d.TryGetProperty(word, out var list) || list.ValueKind != JsonValueKind.Array) return null;
            var said = new RefusedBy(new(), new());
            Names(d, word, said.Denies);
            Names(d, word + "o", said.Allows);
            return said;
        }
    }
}
