using System;
using System.Collections.Generic;
using GameCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using GameObjectStruct = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace PhoneSelfie;

// Expressions from the phone: the game's own face poses (its "facial/pose/..." animations - what the expression emotes
// play, as VFXEditor lists them), played straight on the character's face slot, here - no emote sent to the game. Held
// while chosen (played again if something else takes the face). Pairs are sent which one; their plugin plays it on you.
internal sealed class HeldFaces {
    internal const int FaceSlot = 2;   // (the timeline sequencer's facial slot)
    private List<(ushort Id, string Name)>? faces;
    private Dictionary<ushort, int>? faceIndex;
    private ushort myFace;
    private int myFacePlays;         // (+1 each "again" - pairs play it again too)
    private sealed class FaceHold { public ushort Id; public int Plays; public ushort Seen = ushort.MaxValue; }
    private readonly Dictionary<nint, FaceHold> faceHolds = ByAddress.Map<FaceHold>();

    /// <summary>The one you hold. 0: none.</summary>
    internal ushort Mine => myFace;

    /// <summary>One of them held: played from its start, the same one again too.</summary>
    internal void Wear(ushort id) {
        myFace = id;
        myFacePlays++;
    }

    internal void Stop() => myFace = 0;
    /// <summary>One's on a face, or not taken off it yet.</summary>
    internal bool Holding => faceHolds.Count > 0;

    /// <summary>The game's face poses: each "facial/pose/..." animation, named after the emote that plays it if one
    /// does (an expression's name first), else after its own key.</summary>
    internal List<(ushort Id, string Name)> All() {
        if(faces != null) return faces;
        var list = new List<(ushort, string)>();
        var index = new Dictionary<ushort, int>();
        try {
            var named = new Dictionary<uint, (string Name, bool Expression)>();
            foreach(var emote in Data.GetExcelSheet<Lumina.Excel.Sheets.Emote>()) {
                var name = emote.Name.ExtractText();
                if(name.Length == 0) continue;
                var expression = emote.EmoteCategory.RowId == 3;
                foreach(var t in emote.ActionTimeline) {
                    if(t.RowId == 0 || t.ValueNullable is not { } row || !row.Key.ExtractText().StartsWith("facial/pose/", StringComparison.Ordinal)) continue;
                    if(!named.TryGetValue(t.RowId, out var had) || (expression && !had.Expression)) named[t.RowId] = (name, expression);
                }
            }
            foreach(var row in Data.GetExcelSheet<Lumina.Excel.Sheets.ActionTimeline>()) {
                var key = row.Key.ExtractText();
                if(!key.StartsWith("facial/pose/", StringComparison.Ordinal) || row.RowId == 0 || row.RowId > ushort.MaxValue) continue;
                if(key.Contains("eyecxl", StringComparison.OrdinalIgnoreCase)) continue;   // (the eyes-only overlays: nothing on their own)
                var name = named.TryGetValue(row.RowId, out var n) ? n.Name : Pretty(key["facial/pose/".Length..]);
                if(NoFace.Contains(name)) continue;
                index[(ushort)row.RowId] = list.Count;
                list.Add(((ushort)row.RowId, name));
            }
        } catch(Exception e) {
            Log.Warning($"[phone] couldn't read the face poses: {e}");
        }
        Log.Debug($"[phone] {list.Count} face poses");
        faceIndex = index;
        Volatile.Write(ref faces, list);   // (last: who sees it has the other too)
        return list;
    }

    // (ones that do nothing played on their own)
    private static readonly HashSet<string> NoFace = new(StringComparer.OrdinalIgnoreCase) { "Distress" };

    internal static string Pretty(string key) {
        var words = key.Replace('_', ' ').Trim();
        return words.Length == 0 ? key : char.ToUpperInvariant(words[0]) + words[1..];
    }

    /// <summary>Where one stands in the list. -1: none of them.</summary>
    internal int IndexOf(ushort id) { All(); return faceIndex!.TryGetValue(id, out var at) ? at : -1; }

    /// <summary>Every frame (the game's thread): the face poses held - yours and pairs'. Played again if the face was
    /// taken over since (an emote, talking); let go of: the face put back to the game.</summary>
    /// <param name="mine">Yours is worn: the phone's up, or the window that writes faces down is open (FaceCapture.cs).</param>
    internal unsafe void Apply(bool mine) {
        using var lentWanted = Spare.Map(out Dictionary<nint, (ushort Id, int Plays)> wanted);
        if(SelfActor() is { } self && mine && myFace != 0) wanted[self.Address] = (myFace, myFacePlays);
        using var lentHeld = Spare.List(faceHolds.Keys, out var held);
        foreach(var who in held) {
            if(wanted.ContainsKey(who)) continue;
            // (let go: the face slot cleared - the game's own face back)
            if(Presence.Has(who) && ((GameObjectStruct*)who)->ObjectKind == FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectKind.Pc) {
                var seq = &((GameCharacter*)who)->Timeline.TimelineSequencer;
                var hold = faceHolds[who];
                // (still ours on the face - not taken over since: the face slot stopped, the game's own face back)
                var now = seq->TimelineIds[FaceSlot];
                if(now == hold.Seen || now == hold.Id || hold.Seen == ushort.MaxValue) seq->SetSlotTimeline(FaceSlot, 0);
            }
            faceHolds.Remove(who);
        }
        foreach(var (who, (id, plays)) in wanted) {
            if(((GameObjectStruct*)who)->ObjectKind != FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectKind.Pc) continue;
            var seq = &((GameCharacter*)who)->Timeline.TimelineSequencer;
            if(!faceHolds.TryGetValue(who, out var hold)) faceHolds[who] = hold = new FaceHold { Id = 0, Plays = plays - 1 };
            var now = seq->TimelineIds[FaceSlot];
            if(hold.Id != id || hold.Plays != plays || (hold.Seen != ushort.MaxValue && now != hold.Seen)) {
                seq->PlayTimeline(id, null);
                hold.Id = id;
                hold.Plays = plays;
                hold.Seen = ushort.MaxValue;   // (what the slot shows for it: seen next frame)
            } else if(hold.Seen == ushort.MaxValue) hold.Seen = now;
        }
    }

    /// <summary>(Unloading) every face pose held let go of now.</summary>
    internal unsafe void Release() {
        foreach(var (who, hold) in faceHolds) {
            if(!Presence.Has(who) || ((GameObjectStruct*)who)->ObjectKind != FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectKind.Pc) continue;
            var seq = &((GameCharacter*)who)->Timeline.TimelineSequencer;
            var now = seq->TimelineIds[FaceSlot];
            // (something else on the face since: left)
            if(now == hold.Seen || now == hold.Id || hold.Seen == ushort.MaxValue) seq->SetSlotTimeline(FaceSlot, 0);
        }
        faceHolds.Clear();
    }
}
