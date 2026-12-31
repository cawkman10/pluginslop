using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using CharacterStruct = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using CharacterModes = FFXIVClientStructs.FFXIV.Client.Game.Character.CharacterModes;
using GameObjectStruct = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;
using FFXIVClientStructs.Havok.Animation.Rig;

namespace GrabbySlappy;

internal sealed class LedAnimation(Action<string> say) {
    internal const ushort Idle = 3;   // normal/idle
    private Dictionary<uint, string>? timelineKeys;
    private ushort lastSwim;

    internal IReadOnlyDictionary<uint, string> TimelineNames() {
        if(timelineKeys == null) {
            timelineKeys = new Dictionary<uint, string>();
            try {
                foreach(var row in Data.GetExcelSheet<Lumina.Excel.Sheets.ActionTimeline>())
                    timelineKeys[row.RowId] = row.Key.ExtractText();
            } catch(Exception e) { Log.Warning($"[lead] couldn't read the animation names: {e}"); }
        }
        return timelineKeys;
    }

    /// <summary>An animation's name (its ActionTimeline key, e.g. "normal/idle").</summary>
    internal string TimelineKey(uint id) => TimelineNames().TryGetValue(id, out var key) ? key : string.Empty;

    /// <summary>You swimming (or diving): the animation you're in, for those you hold to swim with you (0: not).</summary>
    internal unsafe ushort SelfSwim() {
        if(Moment.You is not { } self) return 0;
        var playing = ((CharacterStruct*)self.Address)->Timeline.TimelineSequencer.GetSlotTimeline(0);
        if(playing == 0) return 0;
        var key = TimelineKey(playing);
        var swim = key.StartsWith("swim", StringComparison.OrdinalIgnoreCase) || key.Contains("/swim", StringComparison.OrdinalIgnoreCase) ||
            key.StartsWith("dive", StringComparison.OrdinalIgnoreCase) || key.Contains("/dive", StringComparison.OrdinalIgnoreCase);
        // (an action in the water - sprint, an emote: still swimming, they keep the last swim; only a plain movement
        // animation that isn't a swim ends it)
        if(!swim && lastSwim != 0 && !key.StartsWith("normal/", StringComparison.OrdinalIgnoreCase)) return lastSwim;
        var result = swim ? (ushort)playing : (ushort)0;
        if(result != lastSwim) {
            if(result != 0 && lastSwim == 0) say($"you're swimming ({key}) - those you hold swim with you");
            else if(result == 0) say($"you stopped swimming (now {key})");
            lastSwim = result;
        }
        return result;
    }
}
