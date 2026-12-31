using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using GameCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace GrabbySlappy;

/// <summary>Where the holding hands go, for one carry - worked out once by the one who carries (the spots found on
/// the other's actual skin) and sent along, so nobody else has to: each spot by the joint of the body it's on, from
/// that joint in the joint's own turned axes (that body's own units), and which way the skin faces there.
/// 0, 1: the carrier's left / right hand, on the carried one. 2, 3: the carried one's left / right, on the carrier.</summary>
internal sealed class CarryFit {
}

/// <summary>Published frame snapshot of one active carry between a carrier and carried actor for the bone poser.</summary>
internal readonly record struct CarryPair(nint Carrier, nint Carried, int Kind, float Weight, float T, float Size, bool Drag, Vector3 DragAt, Quaternion DragTurn, bool Loose, CarryFit? Fit);
