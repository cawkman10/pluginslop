using System;
using System.Numerics;
using CharacterStruct = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using GameObjectStruct = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace PhoneSelfie;

/// <summary>Wires game object tables and client slots into Presence and provides safe native actor address lookups.</summary>
internal static class PresenceGame {
    /// <summary>Where Presence looks: the game's own list, read as it is that moment (Dalamud's is only for its main thread) - the slots
    /// characters of plugins' and GPose's are made in, all of them: one of ours let go of is there till it's taken away - and our loose models,
    /// there as long as they're drawn.</summary>
    internal static unsafe void PresenceStart() {
        static nint InTable(int place) => (nint)FFXIVClientStructs.FFXIV.Client.Game.Object.GameObjectManager.Instance()->Objects.IndexSorted[place].Value;
        static nint InSlot(int slot) {
            var com = FFXIVClientStructs.FFXIV.Client.Game.Object.ClientObjectManager.Instance();
            return com == null || com->BattleCharas[slot].ObjectKind == FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectKind.None ? 0 : (nint)com->GetObjectByIndex((ushort)slot);
        }
        static bool? Loose(nint address) => LooseModels.IsLooseBody(address) ? ((GameObjectStruct*)address)->DrawObject != null : null;
        Presence.Use(InTable, Presence.ListSize, InSlot, OwnObjects.MadeSlots, Loose, line => Log.Warning(line));
    }

    internal static bool ObjectAlive(nint address) => Presence.Has(address);

    /// <summary>Whoever's at an address kept from before - null: gone since, not to be read, or only a loose model's body. (Somebody else may be there by now.)</summary>
    internal static unsafe GameObjectStruct* ObjectAt(nint address, [System.Runtime.CompilerServices.CallerMemberName] string reader = "") =>
        Presence.Has(address, reader) && !LooseModels.Refuses(address, reader) ? (GameObjectStruct*)address : null;
}
