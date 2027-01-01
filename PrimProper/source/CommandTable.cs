using System;
using System.Collections.Generic;
using System.Linq;

namespace GrabbySlappy;

// The first match wins.
internal static class CommandTable {
    internal enum Verb {
        Caffeine, Debug, Mark, Enable, Stop, Dangle, Faces, Signs, Status, StatusName, Props, Games, Bar, BarSettings, Photo, SignsOff, Face, Sign, Emote,
        Fight, Drop, Throw, Phone, ChangePose, Settings, Intro, Window, Carry, Carries, HoldHands, Minion,
    }

    private enum Form { Whole, Optional, Required, Prefix }
    private sealed record Row(Verb Call, string[] Words, Form How = Form.Whole);

    private static readonly Row[] Rows = [
        new(Verb.Caffeine, ["caffeine"], Form.Optional),
        new(Verb.Debug, ["debug"]),
        new(Verb.Mark, ["mark"]),
        new(Verb.Enable, ["on", "off", "toggle"]),
        new(Verb.Stop, ["stop", "letgo", "let go", "let go all", "letgoall"]),
        new(Verb.Dangle, ["dangle"]),
        new(Verb.Faces, ["faces", "face"]),
        new(Verb.Signs, ["signs"]),
        new(Verb.Status, ["status"]),
        new(Verb.StatusName, ["status"], Form.Required),
        new(Verb.Props, ["props"]),
        new(Verb.Games, ["games"]),
        new(Verb.Bar, ["bar"]),
        new(Verb.BarSettings, ["bar settings"]),
        new(Verb.Photo, ["photo"]),
        new(Verb.SignsOff, ["signs off"]),
        new(Verb.Face, ["face"], Form.Required),
        new(Verb.Sign, ["sign", "pose"], Form.Required),
        new(Verb.Emote, ["emote"], Form.Required),
        new(Verb.Fight, ["fight"], Form.Optional),
        new(Verb.Drop, ["drop"]),
        new(Verb.Throw, ["throw"], Form.Prefix),
        new(Verb.Phone, ["phone"]),
        new(Verb.ChangePose, ["cpose"]),
        new(Verb.Carries, ["carries", "carrying"]),
        new(Verb.Carry, ["carry", "pick up", "pickup"]),
        new(Verb.HoldHands, ["hold hands", "holdhands", "hand"]),
        new(Verb.Minion, ["minion"], Form.Optional),
        new(Verb.Settings, ["settings", "config"]),
        new(Verb.Intro, ["intro", "introduction"]),
        new(Verb.Window, [""]),
    ];

    // The tiles show the first spelling of a command.
    private static readonly Dictionary<Verb, string> Labels = Rows.ToDictionary(row => row.Call, row => "/slappy " + row.Words[0]);
    internal static string Text(Verb call) => Labels[call];

    internal static IEnumerable<string> FirstWords() {
        foreach(var row in Rows)
            foreach(var words in row.Words)
                if(words.Length != 0) yield return words.Split(' ', 2)[0];
    }

    internal static IEnumerable<(Verb Call, string Argument)> Matches(string arg) {
        arg = arg.Trim();
        foreach(var row in Rows)
            foreach(var words in row.Words) {
                if(!arg.StartsWith(words, StringComparison.OrdinalIgnoreCase)) continue;
                // A prefix can run straight into the value. Throw takes even the leading spaces.
                if(row.How == Form.Prefix) yield return (row.Call, arg[words.Length..]);
                else if(arg.Length == words.Length) {
                    if(row.How != Form.Required) yield return (row.Call, string.Empty);
                } else if(row.How != Form.Whole && arg[words.Length] == ' ')
                    yield return (row.Call, arg[words.Length..].Trim());
            }
    }
}
