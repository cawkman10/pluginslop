using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using CharacterStruct = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using GameObjectStruct = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace GrabbySlappy;

/// <summary>State, offsets, look, and hands for one client-side spawned actor in the actors' table.</summary>
internal sealed class ActorOne {
    public Own Own = Own.None;
    public nint Address => Own.Address;
    public ushort Index => Own.Index;
    public bool Drawn, Failed;
    public string Label = string.Empty;   // (what it's called in the lists)
    public float Crouch;                  // (down as the crouch key has you: 0 standing - Crouching.Most)
    public readonly HandSlots Hands = new();
}

// (not in the SFW fork: nothing of it ever runs)
internal sealed class Actors {
    internal ActorOne[] Shown { get; } = [];
    internal bool Is(nint who) { return default; }
    internal bool IsLocal(nint who) { return default; }
    internal bool InScene { get; }
    internal ActorOne? OfMine(nint who) { return default; }
    internal nint HandsShown { get; }
    internal ActorOne? Controlled { get; }
    internal ActorOne? Picked() { return default; }
    internal bool Led(nint who) { return default; }
}
