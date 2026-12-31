using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;
using Ape;

namespace GrabbySlappy;

// The hover preview of a hand that'd go the rebuilt way (ArmHold.cs): the arm the click will bring, not the plain way's. A
// search is tens of milliseconds, so it's done in the background, and the ghost made of what it found. Clicked there, the
// hold takes that arm over instead of looking again.
// Who owns what:
//  - the bone update: all the fields below, and an ArmLook's bodies (the live ones' mesh, rig and rest, which never change,
//    with poses of their own: what the hands read this frame isn't touched). The ghost and the click both run there;
//  - the search: an ArmLook's scene and slides, nobody else's. One search at a time - each waits for the one before it to be
//    out - so they're never used by two;
//  - an ArmSearch goes to the background whole, with copies of the poses, and is only read from then on (Seen and Taken: the
//    bone update's alone). What it found comes back as its task's result.
internal sealed partial class Arms {
    /// <summary>What the preview needs for hands on one person's skin.</summary>
    private sealed class ArmLook(ArmScene of) {
        public readonly ArmScene Of = of;                  // the live hands' (never touched: only to know it's still the one there)
    }

    /// <summary>An arm looked for: for whose skin and which hand, where on it (at rest: it's the same spot however they move)
    /// and where that was, what's asked. All in metres round your root, turned as you are.</summary>
    private sealed class ArmSearch(ArmLook look) {
        public readonly ArmLook Look = look;
        public readonly CancellationTokenSource Stop = new();
        public Task<ArmFound?> Found = null!;
    }

    /// <summary>Held: the arm, and where to begin with it. Else no arm holds it there.</summary>
    internal sealed class ArmFound() {
    }
    private readonly ArmLook?[] armLooks = new ArmLook?[2];   // your own skin, and the one of the others the mouse was on last
    private readonly ArmSearch?[] armAsked = new ArmSearch?[2], armSeen = new ArmSearch?[2];   // each hand's newest search; its last one that found something out: what the ghost goes by
    private readonly long[] armLookingSince = new long[2];   // each hand, with nothing to show for it (0: there is)
    private long armWantedAt;                  // when a ghost last asked for the newest search
    private readonly bool[] armRefusedOnce = new bool[2];   // the arm shown wasn't held any more, nor was there another: shown till that's so twice in a row
    private const long ArmUnwanted = 300;   // ms: till the plain ghost's shown; till an arm shown is made sure of again, one refused looked for again; how old one may be that's taken over by a click (which waits 180 before it's a grab); till a search no ghost asks for any more is stopped

    /// <summary>Every frame, after the ghost: what was made for bodies that are gone let go of. And a search
    /// no ghost asks for any more (the mouse off them, on a breast) - but not so soon that a press turning into a grab couldn't take it over.</summary>
    /// <param name="clickTime">What of a press isn't a grab yet, seconds.</param>
    internal void DropArmLooks(float clickTime) {
        for(var i = 0; i < 2; i++) {
            if(armLooks[i] is not { } look || armScenes.TryGetValue(look.Of.On, out var scene) && scene == look.Of) continue;
            armLooks[i] = null;
            if(OfLook(look)) ForgetArmFound();
        }
        if(Environment.TickCount64 - armWantedAt <= MathF.Max(ArmUnwanted, clickTime * 1000 + 100)) return;
        foreach(var asked in armAsked) if(asked is { Found.IsCompleted: false }) asked.Stop.Cancel();
    }

    private bool OfLook(ArmLook look) => armSeen[0]?.Look == look || armSeen[1]?.Look == look || armAsked[0]?.Look == look || armAsked[1]?.Look == look;

    /// <summary>The hover begins anew: what was found before is of a body that's moved on since.</summary>
    internal void ForgetArmFound() {
        foreach(var asked in armAsked) asked?.Stop.Cancel();
        Array.Clear(armAsked);
        Array.Clear(armSeen);
        Array.Clear(armRefusedOnce);
        Array.Clear(armLookingSince);
    }
}
