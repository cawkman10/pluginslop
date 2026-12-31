using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

internal sealed partial class Holds {
    // (each hand stroking: whose hands - yours, or in GPose anyone's - and which; whose shaft, the hold)
    private readonly Dictionary<(nint On, int Side), (nint From, HandHold Hold)> handDps = new();

    /// <summary>A hand DPS's hold is its own: the mouse neither takes that hand nor lets go of it. (Either way the DPS took it back the next frame,
    /// from weight 0: the hand left the shaft and came again.)</summary>
    private bool DpsHolds(HandHold? hold) {
        if(hold is { Releasing: false }) foreach(var going in handDps.Values) if(going.Hold == hold) return true;
        return false;
    }
}
