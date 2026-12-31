using System;
using System.Numerics;

namespace PhoneSelfie;

// A leash's look is a key: its type (left out: the chain), its skin, its handle's colour (left out: the skin's own) -
// "gold", "gold|5a1020", "leather/gold|5a1020" (sRGB hex)
/// <summary>What a look's key says, and the names of the files every one of them has.</summary>
internal static class LookKeys {
    internal const string DefaultType = "chain";

    /// <summary>The type part of a look's key ("leather/gold|5a1020" - no type: the chain).</summary>
    internal static string TypePart(string key) => key.IndexOf('/') is var slash and >= 0 ? key[..slash] : DefaultType;

    /// <summary>The handle colour of a look's key (sRGB, 0..1) - null: the skin's own leather.</summary>
    internal static Vector3? HandlePart(string key) {
        var bar = key.IndexOf('|');
        if(bar < 0 || key.Length - bar - 1 != 6 || !uint.TryParse(key[(bar + 1)..], System.Globalization.NumberStyles.HexNumber, null, out var rgb)) return null;
        return new Vector3((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF) / 255f;
    }

    internal static string LookKey(string type, string skin, Vector3? handle) {
        var key = type == DefaultType ? skin : $"{type}/{skin}";
        if(handle is not { } c) return key;
        int R(float v) => (int)MathF.Round(Math.Clamp(v, 0, 1) * 255);
        return $"{key}|{R(c.X):x2}{R(c.Y):x2}{R(c.Z):x2}";
    }

    internal const string ModelMaterialPath = "chara/monster/m8146/obj/body/b0001/material/v0001/mt_m8146b0001_a.mtrl";

    internal static string FileNameOf(string path) {
        var name = path.Replace('/', '\\');
        var slash = name.LastIndexOf('\\');
        return slash >= 0 ? name[(slash + 1)..] : name;
    }
}
