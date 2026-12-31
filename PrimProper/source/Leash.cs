using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Ape.Posing;
using Dalamud.Game.ClientState.Objects.Enums;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;
using GameCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using GameObjectStruct = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;
using Skeleton = FFXIVClientStructs.FFXIV.Client.Graphics.Render.Skeleton;

namespace GrabbySlappy;

// Leashes: each one clipped on someone is a line - its handle in one of your hands (up to 3 a hand, 6 in all), them
// walking off to that side of you, each further out than the one before. A free leash can be carried (both hands)
// as well, to clip on someone next.
internal sealed class LeashLine {
    public nint Actor;
    public float Length = 1;  // (this one's leash: how far out their spot is - Ctrl + the mouse wheel over them)
}

internal sealed partial class Rig {
    internal int[]? LeashBones;                                             // (j_leash_NN by number: LeashBoneN)
}
