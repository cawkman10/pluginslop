using System;
using System.Numerics;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using CharacterStruct = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using CharacterModes = FFXIVClientStructs.FFXIV.Client.Game.Character.CharacterModes;
using GameObjectStruct = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace GrabbySlappy;

// A synced pair you lead by the hand, on your screen: a copy of them (like an NPC's - placed and animated by you, so
// nothing jitters) with everything Mare has put on the real one carried over locally: their mods and outfit (the copy
// is linked to them in Penumbra - Glamourer follows that), their body (their Customize+ profile, put on the copy for
// the while), their heels (drawn as high). The real one is hidden and really walks along underneath.
internal sealed partial class Companions {
    /// <summary>Penumbra: the copy is a copy of them (their collection - Mare's for them - and so their mods, Glamourer
    /// their outfit).</summary>
    internal void LinkCopy(int copyIndex, int originalIndex) {
        foreach(var label in new[] { "Penumbra.SetCutsceneParentIndex.V5", "Penumbra.SetCutsceneParentIndex" })
            try {
                var result = Interface.GetIpcSubscriber<int, int, int>(label).InvokeFunc(copyIndex, originalIndex);
                CloneSay($"Penumbra: copy (object {copyIndex}) linked to them (object {originalIndex}): {result}");
                return;
            } catch(Exception) { }
        CloneSay("couldn't link the copy to them in Penumbra (Penumbra missing?) - it may show without their mods");
    }

    internal void LinkPairsAgain() {
        foreach(var c in npcClones) if(c.Pair && CloneAlive(c) && OriginalAlive(c)) LinkAgain(c.Clone, c.Original);
    }

    internal unsafe void LinkAgain(nint copy, nint original) {
        GameObjectStruct* one = ObjectAt(copy), of = ObjectAt(original);
        if(one != null && of != null) LinkCopy(one->ObjectIndex, of->ObjectIndex);
    }

    internal bool PairHidden(nint address, bool includeCopy) {
        foreach(var c in npcClones) if(c.Pair && c.Swapped && (c.Original == address || includeCopy && c.Clone == address)) return true;
        return false;
    }

    /// <summary>The copy of this pair walking with you (0: none) - their hands, their walking data go to it.</summary>
    internal nint PairCopyOf(nint original) {
        foreach(var c in npcClones) if(c.Pair && c.Swapped && c.Original == original) return c.Clone;
        return 0;
    }

    /// <summary>The real pair a copy is of (0: not a pair's copy).</summary>
    internal nint PairOfCopy(nint copy) {
        foreach(var c in npcClones) if(c.Pair && c.Clone == copy) return c.Original;
        return 0;
    }
}
