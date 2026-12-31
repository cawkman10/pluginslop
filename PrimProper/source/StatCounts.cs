using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;

namespace GrabbySlappy;

/// <summary>The statistics: counted into your settings, and written to a file of their own (CountsFile) now and then.</summary>
/// <param name="tally">What's counted of a DPS: written with the rest.</param>
internal sealed class StatCounts(Settings yours) {
    private bool dirty;

    /// <summary>One more - with the statistics on.</summary>
    internal void Count(ref int stat) { if(!yours.StatsOn) return; stat++; dirty = true; }
}
