using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using System.Text.Json;
using CharacterStruct = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using ObjectKind = Dalamud.Game.ClientState.Objects.Enums.ObjectKind;

namespace GrabbySlappy;

// (not in the SFW fork: nothing of it ever runs)
internal sealed class Toybox {
    internal int HeldIn(int side) => -1;   // (no toy, ever)
    internal void PutAway(int side) { }
    internal void PutAway() { }
}
