using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace PhoneSelfie;

// When what's ours in the world is taken away: never while something may still be drawing it, never twice, and never what's somebody
// else's by now. No game in here: what it asks of it is given to it (OwnObjectsGame.cs), or made up: tests/OwnObjects.

/// <summary>Whether one of ours is still there: hidden and about to be taken away - or not there any more, for good.</summary>
internal enum OwnIs { There, Going, Gone }

/// <summary>One character of ours, given out as it's made (OwnCharacters.Made) and kept by whoever wanted it. Asked each time whether it's
/// there. Another one in its slot isn't ours: ours is gone then, never "moved" - and once it was seen gone it stays gone, whoever's made
/// there after. (The game makes characters in a fixed store: the next one in that slot is at the same address. One of ours made there is
/// told apart always; somebody else's only if the slot was looked at in between - every bone update does.)</summary>
/// <param name="at">Who's in a slot, 0: nobody.</param>
internal sealed class Own(Func<ushort, nint> at, ushort index, nint address) {

    internal readonly ushort Index = index;
    internal readonly nint Address = address;   // (where it was made: it stays, to forget by what was kept of it)
    /// <summary>Hidden since then.</summary>
    internal double? HiddenAt;
    private volatile bool gone = address == 0;

    internal OwnIs Is {
        get {
            if(!gone && at(Index) != Address) gone = true;
            return gone ? OwnIs.Gone : HiddenAt != null ? OwnIs.Going : OwnIs.There;
        }
    }
    internal bool There => Is == OwnIs.There;
}

/// <summary>The characters we made: those there, and those let go of.</summary>
/// <param name="at">Who's in a slot, 0: nobody.</param>
/// <param name="hide">...hidden: the game takes its model down.</param>
/// <param name="delete">...taken away.</param>
internal sealed class OwnCharacters() {

    private readonly object gate = new();   // (as far as read all of it's on the game's thread, unloading too: kept till that's been seen)
    private readonly List<Own> made = new();

    internal int Count { get { lock(gate) return made.Count; } }

    /// <summary>Made, but not in the game's list of skeletons yet.</summary>
    internal int WaitingForDraw(Func<nint, bool> drawn) {
        lock(gate) {
            var waiting = 0;
            foreach(var one in made) if(one.There && !drawn(one.Address)) waiting++;
            return waiting;
        }
    }
}

/// <summary>The loose models - and lights - let go of: hidden at once, destroyed once they've been hidden for a moment and aren't loading any more - and only
/// those the world still has. What it hasn't, the game's freed: not touched again. All of it in the game's tick.</summary>
/// <param name="world">All that's in the world, put in the set. False: there's no world.</param>
/// <param name="loaded">Has it loaded, or failed to?</param>
internal sealed class RetiredModels(Func<HashSet<nint>, bool> world, Func<nint, bool> loaded, Action<nint> hide, Action<nint> destroy) {
    internal const double HiddenFor = .3, LoadsAtMost = 6;   // (seconds. Longer than that: it's not going to load)

    private sealed class One { public nint Model; public double MadeAt, At; public Action? Ended; public bool Hidden; }
    private readonly List<One> ones = new();
    private readonly HashSet<nint> there = new();

    internal int Count => ones.Count;

    /// <param name="ended">(Still loading) told once that's over, one way or another.</param>
    internal void Add(nint model, double madeAt, double now, Action? ended) {
        if(model == 0 || ones.Exists(o => o.Model == model)) return;
        ones.Add(new One { Model = model, MadeAt = madeAt, At = now, Ended = ended });
    }

    /// <summary>A new one of ours made there: the one let go of at that address was freed by the game, and nobody had looked since. The
    /// world has the address again, so it'd be the new one that's destroyed.</summary>
    internal void Made(nint model) {
        if(ones.Find(o => o.Model == model) is not { } old) return;
        ones.Remove(old);
        old.Ended?.Invoke();
    }

    /// <summary>(Every tick, after the last was let go of.) All: every one now, whatever it's doing.</summary>
    /// <returns>How many the world hadn't any more.</returns>
    internal int Step(double now, bool all = false) {
        if(ones.Count == 0) return 0;
        there.Clear();
        if(!world(there)) there.Clear();
        var gone = 0;
        for(var i = ones.Count - 1; i >= 0; i--) {
            var one = ones[i];
            var has = there.Contains(one.Model);
            if(has && !one.Hidden) { hide(one.Model); one.Hidden = true; }
            var ended = !has || all || now - one.MadeAt >= LoadsAtMost || loaded(one.Model);
            if(ended) { one.Ended?.Invoke(); one.Ended = null; }
            if(has && !all && (!ended || now - one.At < HiddenFor)) continue;
            ones.RemoveAt(i);   // (first: should it fail, it's not tried again)
            if(has) destroy(one.Model); else gone++;
        }
        return gone;
    }
}

/// <summary>Something asked of another thread that's not to be done any more once we've stopped waiting for it.</summary>
internal sealed class LastJob(Action work) {
    private int state;   // (0 not begun, 1 begun, 2 called off)
    internal void Run() { if(Interlocked.CompareExchange(ref state, 1, 0) == 0) work(); }
    /// <summary>False: too late, it's begun.</summary>
    internal bool CallOff() => Interlocked.CompareExchange(ref state, 2, 0) == 0;
}
