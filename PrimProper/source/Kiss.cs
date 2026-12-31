using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using Ape.Posing;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Interface.Utility;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace GrabbySlappy;

// (not in the SFW fork: nothing of it ever runs)
internal sealed class Kissing {
    internal int Count { get; }
    internal bool InPose(nint who) { return default; }
    internal float? Weight(nint who) { return default; }
    internal bool GposeNoCrouch { get; }
}

// The lean and the legs both leave a record, even when a mouth moved for something else.
internal sealed class KissBones(Settings config, ActorSettings actors, Action<nint, BoneSet> noteLowered) {
    private readonly HashSet<nint> kissDone = new();   // (whose bones a kiss - or its legs - changed this frame)
    internal void MarkDone(nint who) { kissDone.Add(who); posed.Add(who); }
    private readonly HashSet<nint> posed = ByAddress.Set();      // (the same till the end of the frame: who's drawn somewhere else than they stand, maybe)
    /// <summary>(The bone update, last of all) everybody whose body's been put somewhere this frame, once.</summary>
    internal void PosedTo(HashSet<nint> into) { into.UnionWith(posed); posed.Clear(); }
    private readonly Dictionary<nint, int> whole = ByAddress.Map<int>();   // (put on a seat, a ride, a lounger with all of them: the frame it was)
    internal void PutWhole(nint who) => whole[who] = renderFrame;

    /// <summary>The bones as a kiss leaves them, noted for each one posed: what Customize+ &amp; co do to them after is
    /// measured against this next frame (Hands.cs) - left at what the hands noted earlier in the frame, all a kiss moved
    /// after that was taken for another plugin's doing and undone: the arms thrown about.</summary>
    internal void KissRecord() {
        if(kissDone.Count == 0) return;
        foreach(var who in kissDone) {
            if(!ObjectAlive(who)) continue;
            RecordPre(who);
            Follow(who);
        }
        kissDone.Clear();
    }

    /// <summary>Where they clicked their own lips, off where they are: theirs as sent, yours as set. Zero: they didn't.</summary>
    internal Vector3 LipsClicked(nint actor) => actors.Mine(actor) ? (config.LipsOffsetSet ? config.LipsOffset : Vector3.Zero) : actors.StyleOf(actor) is { Kiss.LipsOffset: { } theirs } ? theirs : Vector3.Zero;

    /// <summary>What's been turned and moved, kept track of (so it isn't added twice to a pose the game doesn't make
    /// again) - and the face's, the hair's, a hat's skeleton taken along with the head.</summary>
    internal unsafe void KissDone(nint actor, Body body, hkaPose* pose, int count, BoneMap<hkQsTransformf> before, BoneSet touched) {
        MarkDone(actor);
        BodyFor(actor).KissPosedFrame = renderFrame;
        noteLowered(actor, touched);
        foreach(var index in touched) {
            if(index < 0 || index >= count) continue;
            var bone = BoneAt(pose, index, hkaPose.PropagateOrNot.DontPropagate);
            if(bone == null) continue;
            body.Last[index] = new Written { Valid = true, Base = before[index], Result = *bone };
        }
        MoveHungSkeletons(actor, pose, before);
    }
}
