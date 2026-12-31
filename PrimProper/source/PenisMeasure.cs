using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;

namespace GrabbySlappy;

// How thick the penis really is: read from the character's own models (the body mod Penumbra gives them) - the
// vertices weighted to the shaft bones, and how far they sit from the shaft's middle line. Done once per outfit
// (in the background), kept over a redraw in the same one; the hand's tube uses it, grown live with the bones' scale (Customize+, height).
internal static class PenisMeasure {
    // (Number: whose. Content: of what they wore, 0: not all of it could be read)
    private static readonly Dictionary<nint, (WornLooks.Generation Draw, float Radius, bool Shown, uint Number, ulong Content)> measuredFrom =
        ByAddress.Map<(WornLooks.Generation, float, bool, uint, ulong)>();
    private static readonly Dictionary<nint, long> penisAskedAt = ByAddress.Map<long>();
    internal static readonly Dictionary<nint, (uint Number, long Asked)> measuring = new(Presence.ListSize);
    private static Reading? reading;
    internal static string measureNote = string.Empty;
    private sealed class Reading() {
    }

    internal static void ForgetMeasurements() {
        reading = null;
        measuring.Clear();
        measuredFrom.Clear();
        penisAskedAt.Clear();
        measureNote = string.Empty;
    }
}
