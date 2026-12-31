using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using CharacterStruct = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using GameObjectStruct = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace GrabbySlappy;

// NPCs and pairs walking in place of the real ones, on your screen.
internal sealed partial class Companions() {

    // An NPC you lead off is only drawn while you're near where it really is (the game drops it further away). So a
    // copy made on your side (its look as the game has it - vanilla, nothing to sync) takes over while you lead it:
    // the real one is hidden where it stands, the copy walks with you, and letting go puts the real one back.
    private sealed class NpcClone {
        public nint Original;
        public Own Own = Own.None;
        public nint Clone => Own.Address;
        public uint EntityId, BaseId;
        public bool Swapped;
        public bool Pair;                    // a copy of a synced player (their mods on it; the real one walks along hidden)
    }
    private readonly List<NpcClone> npcClones = new();
    private string cloneNote = string.Empty;                 // (debug: what the copies last did)

    internal void CloneSay(string note) {
        cloneNote = note;
        Log.Information($"[NPC copy] {new OurText(note)}");
    }

    /// <summary>The copy's still there. (Somebody else in its slot: it's gone - it doesn't move.)</summary>
    private bool CloneAlive(NpcClone c) => c.Own.There;

    /// <summary>The real NPC is still there (the same one - not something else in its place).</summary>
    private unsafe bool OriginalAlive(NpcClone c) {
        foreach(var obj in Objects)
            if(obj.Address == c.Original) {
                var o = (GameObjectStruct*)c.Original;
                return o->EntityId == c.EntityId && o->BaseId == c.BaseId;
            }
        return false;
    }
    internal bool AnyCopies => npcClones.Count != 0;

    /// <summary>A real NPC hidden while its copy walks with you (not to be grabbed: the copy is).</summary>
    internal bool HiddenForClone(nint actor) {
        foreach(var c in npcClones) if(c.Swapped && c.Original == actor) return true;
        return false;
    }

    /// <summary>Penumbra: this copy isn't a copy of you (no mods / outfit of yours on it).</summary>
    internal void Unparent(int objectIndex) {
        foreach(var label in new[] { "Penumbra.SetCutsceneParentIndex.V5", "Penumbra.SetCutsceneParentIndex" })
            try {
                var result = Interface.GetIpcSubscriber<int, int, int>(label).InvokeFunc(objectIndex, -1);
                CloneSay($"Penumbra link to you undone for copy (object {objectIndex}): {result}");
                return;
            } catch(Exception) { }
        CloneSay("couldn't undo Penumbra's link to you (Penumbra missing?)");
    }

    private readonly System.Collections.Concurrent.ConcurrentDictionary<nint, byte> balloonGone = ByAddress.Shared<byte>();   // (NPCs floated off: not drawn any more)
    private readonly System.Collections.Concurrent.ConcurrentQueue<nint> balloonDespawnAsk = new();   // (NPCs floated off: gone - on the UI side)

    /// <summary>(Turned off, unloading) the NPCs that floated off: shown again.</summary>
    internal unsafe void BringBackFloatedOff() {
        balloonDespawnAsk.Clear();
        foreach(var gone in balloonGone.Keys) {
            if(!ObjectAlive(gone)) continue;
            var obj = (GameObjectStruct*)gone;
            if(obj->DrawObject == null) obj->EnableDraw(); else obj->DrawObject->IsVisible = true;
        }
        balloonGone.Clear();
    }
}
