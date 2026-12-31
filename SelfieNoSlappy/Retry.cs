using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PhoneSelfie;

/// <summary>Something that failed: left alone for a while, then tried again - twice as long after each time in a row, up to the longest, never for
/// good. A minute without failing: the first wait again. Seconds, by whatever clock it's asked with. No game in here (tests/FilesAhead).</summary>
internal sealed class Retry(double first = 5, double longest = 60) {
    internal const double GoodAgainAfter = 60;
    private double wait, till = double.NegativeInfinity;

    internal bool Rests(double now) => now < till;

    /// <summary>For how long it's left alone now. (Failed again while it is: that's the same time.)</summary>
    internal double Failed(double now) {
        if(Rests(now)) return wait;
        wait = Forgotten(now) ? first : Math.Min(wait * 2, longest);
        till = now + wait;
        return wait;
    }

    internal bool Forgotten(double now) => now - till >= GoodAgainAfter;
}
