using System;
using System.Collections.Generic;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.Havok.Animation.Playback.Control.Default;

namespace GrabbySlappy;

/// <summary>Somebody as the game draws them this moment: their model, the animations on it, where their bones are. Asked each time, nothing kept.</summary>
internal static class DrawnNow {
    /// <summary>Their model drawn now (0: none).</summary>
    internal static unsafe nint DrawOf(nint actor) => (nint)DrawnObject(actor);
    internal static unsafe DrawObject* DrawnObject(nint actor) => actor == 0 ? null : ((FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)actor)->DrawObject;
}
