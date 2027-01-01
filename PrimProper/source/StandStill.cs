using System;
using System.Collections.Generic;
using System.Numerics;

namespace GrabbySlappy;

/// <summary>People who have each other, by the hand or in their arms: whether they all stand. Then they're worked out some thirty times a second and carried on
/// in between, like everybody else (Between.cs). Once one of them goes anywhere: every frame, from that one on.</summary>
internal sealed class StandStill {
    private const float Slow = .10f, Slowly = .5f, Off = .004f, Turned = .9999f;      // (m/s, radians/s; from where they were worked out: m, the half turn's cosine)
    private const long After = 250;
    private record struct Stood(nint Who, Vector3 At, Quaternion Turn);
    private List<Stood> now = new(8), last = new(8);
    private long from, since;
    private bool still = true, rests, steady = true, goes;

    internal void Begin() { (now, last) = (last, now); now.Clear(); still = steady = true; }

    /// <summary>(As they're posed) this one's one of them.</summary>
    internal void Add(nint who) {
        foreach(var one in now) if(one.Who == who) return;
        if(!Root(who, out var at, out var turn, out _)) { still = steady = false; return; }
        now.Add(new(who, at, turn));
        var dt = MathF.Max(lastDt, .001f);
        foreach(var was in last)
            if(was.Who == who) {
                var half = Slowly * dt / 2;
                still &= Vector3.DistanceSquared(was.At, at) < Slow * Slow * dt * dt && MathF.Abs(Quaternion.Dot(was.Turn, turn)) > 1 - half * half / 2 - 1e-6f;
                return;
            }
        still = steady = false;
    }

    internal void Stirs() => still = steady = false;

    internal void End() {
        var clock = Environment.TickCount64;
        if(!steady) since = clock + After;
        goes = steady && clock >= since;
        if(!still) from = clock + After;
        rests = still && clock >= from;
    }

    /// <summary>They have each other for good, wherever they go.</summary>
    internal bool Steady => goes;

    /// <summary>They all stand, and where they were when they were last posed.</summary>
    internal bool Rests {
        get {
            if(!rests) return false;
            foreach(var one in now)
                if(!Root(one.Who, out var at, out var turn, out _) || Vector3.DistanceSquared(at, one.At) > Off * Off || MathF.Abs(Quaternion.Dot(turn, one.Turn)) < Turned) return rests = false;
            return true;
        }
    }
}
