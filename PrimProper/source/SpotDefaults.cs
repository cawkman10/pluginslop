using System.Numerics;

namespace GrabbySlappy;

// (not in the SFW fork: nothing of it ever runs)
internal static class SpotDefaults {
    internal const int DpsTits = DpsLink.Tits;
    internal static readonly Vector3 TitsFrontL = new(0.991f, 0.055f, -0.121f);
    internal static readonly Vector3 TitsFrontR = new(0.991f, 0.055f, 0.121f);
    internal const float TitsBreastLength = 0.1193f;
    internal static string DpsBone(int which) => which == 2 ? "j_kao" : which == DpsLink.Tits ? "j_sebo_c" : "j_kosi";
}
