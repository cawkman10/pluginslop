using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Ape.Posing;
using Dalamud.Game.ClientState.Objects.Enums;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;
using GameCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using GameObjectStruct = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;
using Skeleton = FFXIVClientStructs.FFXIV.Client.Graphics.Render.Skeleton;

namespace GrabbySlappy;

/// <summary>Something thrown has hit them: their back and neck go with it, over fast and up again slower, and they stagger.</summary>
internal sealed class Staggers(Scene scene, HandFrame handFrame, LedAnimation timelines) {
    private sealed class One { public float T, Degrees; public Vector3 Toward; public bool Done; }
    private readonly System.Collections.Concurrent.ConcurrentDictionary<nint, One> going = ByAddress.Shared<One>();

    internal bool Recently(nint who) => going.TryGetValue(who, out var had) && had.T < .35f;
    internal void KnockBack(nint who, Vector3 toward, float degrees) => going[who] = new One { Toward = toward, Degrees = degrees };

    private ushort? stagger;
    /// <summary>The game's own animation of being hit. 0: not found.</summary>
    internal ushort Animation() {
        if(stagger is { } known) return known;
        foreach(var (id, key) in timelines.TimelineNames()) if(id <= ushort.MaxValue && string.Equals(key, "normal/damage", StringComparison.OrdinalIgnoreCase)) { stagger = (ushort)id; break; }
        return stagger ??= 0;
    }

    /// <summary>(The bone update, after the arms.)</summary>
    internal bool Any => !going.IsEmpty;
    internal void Apply() {
        foreach(var (who, one) in going) {
            one.T += lastDt;
            if(one.T > 1.2f && one.Done || !ObjectAlive(who)) { going.TryRemove(who, out _); continue; }
            var much = Curve(one.T);
            BendBody(who, one.Toward, one.Degrees * much, one.Done = much <= 0 && one.T > .1f);
        }
    }

    private static float Curve(float t) => t < 0.1f ? SmoothStep(t / 0.1f) : t < 0.25f ? 1 : t < 0.9f ? 1 - SmoothStep((t - 0.25f) / 0.65f) : 0;

    private static readonly float[] BendShares = [0.35f, 0.3f, 0.2f, 0.15f];   // (spread down the back: the lower back most, the neck least)
    private MotionTransform[] bendModel = [];

    /// <summary>The back and neck bent toward a spot (world) - <paramref name="amount"/> of the furthest bend (never
    /// past pointing right at it); the head turned back up part of the way.</summary>
    private unsafe void BendBody(nint actor, Vector3 towardWorld, float degrees, bool done) {
        var pose = Pose(actor, out _);
        if(pose == null || pose->ModelInSync == 0 || !Root(actor, out var rootAt, out var rootTurn, out var rootScale)) return;
        var body = HandBody(actor);
        var waist = BoneIndex(body, pose, "j_sebo_a");
        if(waist < 0 || BoneIndex(body, pose, "j_kubi") < 0) return;
        using var lentTouched = Spare.Bones(out BoneSet touched);
        using var lentStarts = Spare.Bones(out BoneMap<hkQsTransformf> starts);
        foreach(var index in Subtree(body, pose, waist)) {
            var bone = BoneAt(pose, index, hkaPose.PropagateOrNot.DontPropagate);
            if(bone == null) continue;
            var start = handFrame.StartAfterHands(body, actor, index, *bone);
            *bone = start;
            starts[index] = start;
        }
        if(done || degrees <= 0.01f) {
            foreach(var index in starts.Keys) if(!scene.Posed.Has(actor, index) && !Lowered(actor, index)) body.Last.Remove(index);
            return;
        }
        var count = pose->Skeleton->Bones.Length;
        if(count > pose->ModelPose.Length) return;
        if(bendModel.Length < count) bendModel = new MotionTransform[count];
        for(var i = 0; i < count; i++) bendModel[i] = StanceReach.Transform(pose->ModelPose[i]);
        // (the head back up a little: looking at them, not at the floor. The arms still hanging the way they were: the
        // shoulders go with the body, the arms don't swing up with it)
        Span<ReachMove> moves = stackalloc ReachMove[7];
        var frame = new ReachFrame(body.Rig!.StanceRig, bendModel.AsSpan(0, count), new(rootAt, rootTurn, rootScale));
        var bent = BodyReach.BendToward(frame, towardWorld, degrees * MathF.PI / 180, BendShares, 0f, 0.5f, moves);
        if(bent == 0) return;
        foreach(ref readonly var move in moves[..bent]) PutMove(body, pose, move, touched);
        // the face's, hair's, hat's (bunny ears'...) own skeletons: moved with the body bones they hang on
        MoveHungSkeletons(actor, pose, starts);
        foreach(var (index, start) in starts) {
            var bone = BoneAt(pose, index, hkaPose.PropagateOrNot.DontPropagate);
            if(bone == null) continue;
            handFrame.RememberAfterHands(body, actor, index, start, *bone, touched.Contains(index));
        }
    }
}
