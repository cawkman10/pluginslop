using System;
using System.Collections.Concurrent;
using System.IO;
using System.IO.Compression;
using System.Numerics;
using System.Threading;
using Ape;
using Ape.Posing;

namespace PhoneSelfie;

/// <summary>The arm the examples were made for. Reference metres, X outward, Y up, Z forward.
/// The same guide serves both sides. Each hand has an ArmGuideDriver of its own.</summary>
internal static class HandPlace {
    internal const float Upper = .2492f, Fore = .2112f, Arm = Upper + Fore;
}
