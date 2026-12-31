using System.Numerics;

namespace PhoneSelfie;

/// <summary>Where a bone will be drawn, from where it's posed and what was measured of Customize+ (MeasuredBodies.cs, ShotHits.cs).
/// Your head hidden in first person is shrunk down into the neck after all that goes by it, and before the bones are taken to be
/// compared with how they're drawn: what's measured of it then isn't Customize+'s, and can be metres off.</summary>
internal static class DrawnBone {
    /// <summary>What was measured last (in frame <paramref name="changed"/>) is of the hidden head: last taken so in
    /// <paramref name="hidden"/>. Later than changed: taken again since, and not compared yet.</summary>
    internal static bool WasHidden(int hidden, int changed) => hidden >= changed;
}
