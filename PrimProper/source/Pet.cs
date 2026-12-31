using System;
using System.Numerics;
using GameObjectStruct = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace GrabbySlappy;

// Minions: kissed. They've no body like ours (no circles, no skin to touch): the lip kiss key, the kiss button or
// /slappy kiss target with it targeted, and you lean - kneel - down to the top of its head. On your screen.
internal static partial class BodyKind {
    // (a minion drawn as a person isn't one any more: kissed on the lips, held, carried like anyone - Humanized.cs)
    internal static unsafe bool IsMinion(nint actor) =>
        actor != 0 && ((GameObjectStruct*)actor)->ObjectKind == FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectKind.Companion && !IsHumanizedPet(actor);
}
