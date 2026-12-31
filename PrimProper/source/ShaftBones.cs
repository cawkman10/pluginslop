using System;
using System.Linq;

namespace GrabbySlappy;

/// <summary>Which bones a body's shaft is made of.</summary>
internal static class ShaftBones {
    internal const int PenisErect = 0, PenisFlaccid = 1;
    internal const float TipPointMost = 0.3f;     // (the clicked tip: this far from its bone at most, m)
    internal static string TipBone(int mode) => mode == PenisFlaccid ? "iv_funyachin_phy_d" : "iv_ochinko_f";

    internal static readonly string[] ErectBones = { "iv_ochinko_a", "iv_ochinko_b", "iv_ochinko_c", "iv_ochinko_d", "iv_ochinko_e", "iv_ochinko_f" };
    internal static readonly string[] FlaccidBones = { "iv_funyachin_phy_a", "iv_funyachin_phy_b", "iv_funyachin_phy_c", "iv_funyachin_phy_d" };
}
