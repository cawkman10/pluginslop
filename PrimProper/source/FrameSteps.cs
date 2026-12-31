using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace GrabbySlappy;

/// <summary>Parts of a frame, run one after another, each on its own: one that throws costs itself this frame, the ones after it run.
/// It's tried again the next frame. Where the list rests its steps (the bone update's), one that keeps failing is left out for a while,
/// longer each time, but never for good.
/// A list is run by one thread only; what's resting may be asked from another. No game in here: tests/FrameSteps.</summary>
internal sealed class FrameSteps {
    internal const int FailsTillRest = 10;                         // (in a row)
    internal const long FirstRest = 2000, LongestRest = 60000;     // (ms: each rest twice the one before)
    internal const long GoodAgainAfter = 60000;                    // (ms run without failing: the next rest is the first again)
    internal const long SaidEvery = 5000;                          // (ms: the same error, one line)
    private const int MostErrors = 32;                             // (different ones at once: past it they're left unsaid)

    /// <summary>One part: what it does, and what to clean up when that threw. The name goes into the crash note: at most 47 bytes, never a character's.</summary>
    internal sealed class Step(string name, Action run, Action? failed = null, Func<bool>? busy = null) {
        internal readonly Func<bool>? Busy = busy;                 // (null: it's run every frame. Else only while this says so - and now and then)
        internal uint Turn;
        internal long RanAt;
        internal bool Always;                                      // (in a light round too)
        internal bool Did;                                         // (it did something the last time it ran, whatever Busy says)
        internal readonly string Name = name;
        internal readonly Action Run = run;
        internal readonly Action? Failed = failed;
        internal int InARow;                                       // (failures)
        internal long RestTill, Rest, GoodSince = -1;
        internal long FailTill;                                    // (made to fail: a test)
        internal (CrashNote? In, int Number) Noted;                // (its number in the crash note there is)
        internal bool Begun;                                       // (it ran once, or tried to)
    }

    /// <summary>Set: the first runs of these are spread over frames. Null: they all run in the first.</summary>
    internal FirstRuns? Firsts { private get; set; }

    /// <summary>Its parts go by lastDt: each gets the time since it was run last.</summary>
    internal bool Timed { private get; init; }

    /// <summary>Told as the list begins: the time from here on is its steps'.</summary>
    internal Action? Begins { private get; init; }

    private readonly CrashNote.Phase phase;
    private readonly bool rests;
    private readonly Action clear;
    private readonly Action<string, Action> timed;
    private readonly Action<string, Exception> say;
    private readonly Func<long> clock;
    private readonly Step[] steps;
    private readonly Dictionary<(string, Type, MethodBase?), long> said = new();
    private volatile string[] resting = Array.Empty<string>();

    /// <summary>A number that's another once something was done: bones moved, windows drawn. A step that did isn't left out the next frame -
    /// what it shows would flicker.</summary>
    internal Func<int>? Done { private get; init; }
    /// <summary>Whether that was something, by the number from before. Null: any other number is.</summary>
    internal Func<int, bool>? Did { private get; init; }

    /// <summary>A step with nothing to do (its own word: Busy) is run once in this many frames all the same: what it hadn't been told of is seen then.</summary>
    private uint napFor = 1, runs;
    private long ranAt;
    private double every = .016;
    /// <summary>Naps are as long as some rounds of the list: some nine looks a second.</summary>
    private void Paces() {
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        every += (Math.Clamp((now - ranAt) / (double)System.Diagnostics.Stopwatch.Frequency, .001, .1) - every) * .1;
        (ranAt, runs, napFor) = (now, runs + 1, (uint)Math.Clamp((int)(.110 / every), 1, 14));
    }

    private bool Naps(Step step) {
        if(step.Did || !step.Begun || step.InARow > 0 || step.FailTill > 0) return false;
        if((runs + step.Turn) % napFor == 0) return false;
        try { return !step.Busy!(); } catch(Exception) { return false; }
    }

    /// <param name="clear">What a step may have left set on this thread: put back before the first one and after one that failed.</param>
    /// <param name="timed">Runs a step, timing it.</param>
    internal FrameSteps(CrashNote.Phase phase, bool rests, Action clear, Action<string, Action> timed, Action<string, Exception> say, Func<long>? clock, params Step[] steps) =>
        (this.phase, this.rests, this.clear, this.timed, this.say, this.clock, this.steps) = (phase, rests, clear, timed, say, clock ?? (() => Environment.TickCount64), Apart(steps));

    // (they don't all look in the same frame)
    private static uint turns;
    private static Step[] Apart(Step[] steps) {
        foreach(var step in steps) if(step.Busy != null) step.Turn = turns++;
        return steps;
    }

    /// <summary>The steps left out for now (any thread).</summary>
    internal string[] Resting => resting;
    internal bool Rests(string name) => Array.IndexOf(resting, name) >= 0;

    /// <summary>All of them, in order (but what's still waiting for its first run). Throws nothing.</summary>
    /// <param name="light">Only what's to be done in every frame: what's drawn.</param>
    internal void Run(bool light = false) {
        Guarded(clear);
        if(Begins is { } begins) Guarded(begins);
        var note = CrashNote.Now;
        Paces();
        foreach(var step in steps) {
            if(light && !step.Always && !step.Did) continue;
            if(step.Busy != null && Naps(step)) continue;
            if(Timed) { FrameTime.Since((float)((ranAt - step.RanAt) / (double)System.Diagnostics.Stopwatch.Frequency)); step.RanAt = ranAt; }
            // (nothing of it needs the time closer than that: rests and tests of seconds)
            var now = step.RestTill > 0 || step.FailTill > 0 || step.InARow > 0 || step.Rest > 0 || !step.Begun ? clock() : 0;
            if(now < step.RestTill) continue;
            var firsts = step.Begun ? null : Firsts;
            if(firsts?.Room() == false) return;   // (what comes after it hasn't run yet either)
            step.Begun = true;
            var from = firsts?.Now ?? 0;
            try {
                if(note != null) {
                    if(step.Noted.In != note) step.Noted = (note, note.Numbered(step.Name));
                    note.Step(phase, step.Noted.Number);
                }
                if(now < step.FailTill) throw new InvalidOperationException("made to fail (/slappy step fail)");
                if(step.Busy == null || Done is not { } done) timed(step.Name, step.Run);
                else {
                    var before = done();
                    step.Did = true;   // (it throws: again the next frame)
                    timed(step.Name, step.Run);
                    step.Did = Did?.Invoke(before) ?? done() != before;
                }
                if(step.InARow > 0 || step.Rest > 0) Went(step, now);
            } catch(Exception ex) { Failed(step, ex, clock()); }
            firsts?.Ran(step.Name, from);
        }
    }

    private void Went(Step step, long now) {
        step.InARow = 0;
        if(step.RestTill > 0) { step.RestTill = 0; Tell(); }
        if(step.GoodSince < 0) step.GoodSince = now;
        else if(now - step.GoodSince >= GoodAgainAfter) step.Rest = 0;
    }

    private void Failed(Step step, Exception ex, long now) {
        Guarded(clear);   // (first: its clean-up runs as yourself, with your settings)
        if(step.Failed != null) { Guarded(step.Failed); Guarded(clear); }
        step.InARow++;
        step.GoodSince = -1;
        // (once it has rested, one more failure is enough for the next)
        var rest = rests && step.InARow >= FailsTillRest;
        if(rest) {
            step.Rest = step.Rest == 0 ? FirstRest : Math.Min(step.Rest * 2, LongestRest);
            step.RestTill = now + step.Rest;
            Tell();
        }
        Say(rest ? $"{step.Name} failed {step.InARow} times in a row, left out for {step.Rest / 1000} s" : $"{step.Name} failed", step.Name, ex);
    }

    /// <summary>An error into the log, the same one (what failed, its kind, where it was thrown) once every few seconds.</summary>
    internal void Say(string line, string what, Exception ex) => Guarded(() => {
        var now = clock();
        var error = (what, ex.GetType(), ex.TargetSite);
        if(said.TryGetValue(error, out var at) && now - at < SaidEvery) return;
        foreach(var (old, when) in said) if(now - when >= SaidEvery) said.Remove(old);
        if(said.Count >= MostErrors) return;
        said[error] = now;
        say(line, ex);
    });

    private void Tell() => resting = steps.Where(s => s.RestTill > 0).Select(s => s.Name).ToArray();

    private static void Guarded(Action run) { try { run(); } catch(Exception) { } }
}

/// <summary>The first run of each of a frame's parts, spread over frames: what one sets up, reads and loads then would all land in one frame, and hold
/// the game up. Shared by lists run one after another: once a frame's first runs have had their time, what hasn't run yet waits for the next frame -
/// in order, so nothing has its first run before what comes ahead of it. One a frame at least.</summary>
internal sealed class FirstRuns(Func<double>? clock = null) {
    internal const double Most = 8;   // (ms a frame. The one that goes past it still ends)

    private readonly Func<double> clock = clock ?? (() => System.Diagnostics.Stopwatch.GetTimestamp() * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
    private double spent, longest;
    private int ranNow, ran, frames;
    private bool waits;
    private (string Name, double Ms) slowest;

    internal double Now => clock();

    /// <summary>A frame starts. Once all of them had their first run: how that went, for the log.</summary>
    internal string? Frame() {
        string? told = null;
        if(ranNow > 0) {
            ran += ranNow;
            frames++;
            longest = Math.Max(longest, spent);
            if(!waits) {
                told = FormattableString.Invariant($"{ran} parts of the frame run for the first time, over {frames} frames: {longest:0} ms at most in one, '{slowest.Name}' the slowest with {slowest.Ms:0}");
                (ran, frames, longest, slowest) = (0, 0, 0, default);
            }
        }
        (spent, ranNow, waits) = (0, 0, false);
        return told;
    }

    /// <summary>Another may have its first run in this frame.</summary>
    internal bool Room() {
        if(spent < Most) return true;
        waits = true;
        return false;
    }

    internal void Ran(string name, double from) {
        var ms = clock() - from;
        spent += ms;
        ranNow++;
        if(ms >= slowest.Ms) slowest = (name, ms);
    }
}
