using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace PhoneSelfie;

internal static unsafe partial class SkinLibrary {

    // Windows-1252's characters 0x80..0x9F (the rest map to themselves)
    private static readonly char[] Cp1252High = {
        '\u20AC', '\u0081', '\u201A', '\u0192', '\u201E', '\u2026', '\u2020', '\u2021', '\u02C6', '\u2030', '\u0160', '\u2039', '\u0152', '\u008D', '\u017D', '\u008F',
        '\u0090', '\u2018', '\u2019', '\u201C', '\u201D', '\u2022', '\u2013', '\u2014', '\u02DC', '\u2122', '\u0161', '\u203A', '\u0153', '\u009D', '\u017E', '\u0178',
    };

    private static readonly System.Text.UTF8Encoding StrictUtf8 = new(false, true);

    /// <summary>The path a game resource was loaded from: its bytes are UTF-8 (the game's own, a mod's folder in
    /// Chinese, Japanese, Cyrillic... as much as in English) - read as such, not as Windows' own language's text (on a
    /// Chinese Windows that's GBK: a Chinese mod folder came out as other characters, the file not found, nothing of
    /// that body read). Not UTF-8 after all: as it was read before.</summary>
    internal static string ResourcePath(ref FFXIVClientStructs.STD.StdString name) {
        try { return StrictUtf8.GetString(name.AsSpan()); }
        catch { return FixPath(name.ToString()); }
    }

    /// <summary>A file path the game gave as UTF-8 but that came out read as Windows text ("† nails" -> "â€ nails"):
    /// turned back into the real name. Paths that are fine stay as they are.</summary>
    internal static string FixPath(string path) {
        var plain = true;
        foreach(var c in path) if(c > 0x7F) { plain = false; break; }
        if(plain) return path;
        var bytes = new byte[path.Length];
        for(var i = 0; i < path.Length; i++) {
            var c = path[i];
            if(c <= 0xFF && (c < 0x80 || c > 0x9F)) { bytes[i] = (byte)c; continue; }
            var high = Array.IndexOf(Cp1252High, c);
            if(high < 0 && c is >= '\u0080' and <= '\u009F') high = c - 0x80;
            if(high < 0) return path;                       // a real non-Western character: it's already right
            bytes[i] = (byte)(0x80 + high);
        }
        try {
            return new System.Text.UTF8Encoding(false, true).GetString(bytes);
        } catch {
            return path;                                    // not UTF-8 after all
        }
    }
}
