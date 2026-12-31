using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace SlappyProps;

// The props' files in one piece: those of a sort one after another, so what's alike in them is only in there once. A zip packs each by itself, and was
// a fifth bigger. Made from that zip (Write: slow, only when a prop's new), unpacked the first time a version's started.
internal static class PackedProps {
    private const int Magic = 0x31505253;                        // ("SRP1")
    public static bool Is(Stream s) { Span<byte> b = stackalloc byte[4]; var at = s.Position; var n = s.ReadAtLeast(b, 4, false); s.Position = at; return n == 4 && BitConverter.ToInt32(b) == Magic; }

    /// <summary>All of them into that folder - nowhere else, whatever they're called.</summary>
    public static void Unpack(Stream from, string folder) {
        var root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar; using var r = new BinaryReader(from, Encoding.UTF8, true); if(r.ReadInt32() != Magic) throw new InvalidDataException("not a pack of props"); var some = new byte[1 << 16];
        for(var g = r.ReadInt32(); g > 0; g--) {
            var files = new (string Name, int Length)[r.ReadInt32()]; for(var i = 0; i < files.Length; i++) files[i] = (r.ReadString(), r.ReadInt32()); var size = r.ReadInt32(); var next = from.Position + size;
            using(var all = new BrotliStream(from, CompressionMode.Decompress, true)) foreach(var (name, length) in files) {
                var to = Path.GetFullPath(Path.Combine(folder, name)); if(!to.StartsWith(root, StringComparison.OrdinalIgnoreCase) || length < 0) throw new InvalidDataException(name); Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                using var file = File.Create(to); for(var left = length; left > 0;) { var n = all.Read(some, 0, Math.Min(left, some.Length)); if(n <= 0) throw new EndOfStreamException(name); file.Write(some, 0, n); left -= n; }
            }
            from.Position = next;   // (read on a little past its end)
        }
    }
}
