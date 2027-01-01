using System;
using System.Numerics;
using System.Text.Json;

namespace GrabbySlappy;

// What pairs are told of a face, and what's heard of theirs: a DPS's own and the idle one. Used by name alone (Globals.cs).
internal static class FaceSaid {
    internal const float TongueLiftMost = 30f;   // (degrees up or down)
    internal static float TongueTurn(float degrees) => float.IsFinite(degrees) ? Math.Clamp(degrees, -TongueLiftMost, TongueLiftMost) : 0;

    // ---------------------------------------------------------------- the idle face

    /// <param name="phoneFace">One picked for the phone: that's worn while it's out.</param>
    internal static string IdleFaceState(Settings s, bool phoneUp, bool phoneFace) {
        if(phoneUp && phoneFace) return string.Empty;
        var combined = CombinedMouth(s);
        var eyes = IdleLookFor(s.IdleFace) != null ? s.IdleFace : 0;
        if(!s.Enabled || (eyes == 0 && combined <= 0)) return string.Empty;
        // Keep the original payload for linked expressions. Older clients ignore the optional values after the fifth:
        // the mouth's and the cheeks' strengths (unlinked or combined), then the mouth's own expression (combined: 0 -
        // none). Eyes 0 (only a mouth): older ones show nothing
        var mouth = s.IdleFaceLinked && combined < 0 ? "" : FormattableString.Invariant(
            $",{(s.IdleFaceLinked ? ClampIdleStrength(s.IdleFaceStrength) : MouthStrength(s.IdleMouthStrength)):0.##},{(s.IdleFaceLinked ? ClampIdleStrength(s.IdleFaceStrength) : MouthStrength(s.IdleCheekStrength)):0.##}");
        if(combined >= 0) mouth += FormattableString.Invariant($",{combined}");
        var state = FormattableString.Invariant($",\"idf\":[{eyes},{ClampIdleStrength(s.IdleFaceStrength):0.##},{(s.IdleFaceTongue ? 1 : 0)},{(s.IdleFaceDrool && !s.IdleFaceTongue ? 1 : 0)},{Math.Clamp(s.IdleFaceTongueLift, -TongueLiftMost, TongueLiftMost):0.#}{mouth}]");
        // (gives way to an animation's own expression: its own key - not said, older ones': worn over it, as ever)
        if(!s.IdleFaceInEmotes && !phoneUp) state += ",\"idfe\":0";
        // (the tongue swung left / right: its own key - older ones leave it)
        if(MathF.Abs(s.IdleFaceTongueSide) >= 0.5f) state += FormattableString.Invariant($",\"idts\":{Math.Clamp(s.IdleFaceTongueSide, -TongueLiftMost, TongueLiftMost):0.#}");
        return state;
    }

    internal static void ReceiveIdleFace(RemotePlayer remote, JsonElement d) {
        remote.Expression.IdleFace = null;
        remote.Expression.IdleTongueLift = 0;
        remote.Expression.IdleFaceInEmotes = !(d.Says("idfe", out var through) && through.NumInt32(out var over) && over == 0);
        remote.Expression.IdleTongueSide = d.Says("idts", out var ts) && ts.ValueKind == JsonValueKind.Number && ts.TryGetSingle(out var swung) && float.IsFinite(swung)
            ? Math.Clamp(swung, -TongueLiftMost, TongueLiftMost) : 0f;
        if(!d.Says("idf", out var a) || a.ValueKind != JsonValueKind.Array || a.GetArrayLength() < 2) return;
        if(!a[0].NumInt32(out var id) || !a[1].NumSingle(out var strength) || !float.IsFinite(strength)) return;
        // (combined: the mouth's own expression - 0 none; -1 not combined)
        var mouthStyle = a.GetArrayLength() > 7 && a[7].NumInt32(out var other) ? (IdleLookFor(other) != null ? other : 0) : -1;
        if(mouthStyle > 0 && mouthStyle == id) mouthStyle = -1;
        if(IdleLookFor(id) == null && mouthStyle <= 0) return;
        var tongue = a.GetArrayLength() > 2 && a[2].NumInt32(out var t) && t == 1;
        var drool = !tongue && a.GetArrayLength() > 3 && a[3].NumInt32(out var wet) && wet == 1;
        var mouth = a.GetArrayLength() > 5 && a[5].NumSingle(out var blend) && float.IsFinite(blend)
            ? MouthStrength(blend) : ClampIdleStrength(strength);
        // (the cheeks: their own - else with the upper face, as before they had one)
        var cheeks = a.GetArrayLength() > 6 && a[6].NumSingle(out var puff) && float.IsFinite(puff)
            ? MouthStrength(puff) : ClampIdleStrength(strength);
        remote.Expression.IdleFace = (id, ClampIdleStrength(strength), tongue, drool, mouth, cheeks, mouthStyle);
        if(a.GetArrayLength() > 4 && a[4].NumSingle(out var tipped) && float.IsFinite(tipped)) remote.Expression.IdleTongueLift = Math.Clamp(tipped, -TongueLiftMost, TongueLiftMost);
    }
}
