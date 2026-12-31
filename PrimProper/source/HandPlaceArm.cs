using System;
using System.Collections.Generic;
using System.Numerics;
using Ape.Posing;
using FFXIVClientStructs.Havok.Animation.Rig;

namespace GrabbySlappy;

/// <summary>One hand moved off where it comes: how far it's got, and its arm.</summary>
internal sealed class PlacedHand {
    internal ArmGuideDriver Arm { get; } = new(HandPlace.Guide);
    private Body? owner;
    private Rig? rig;
    private float side;
    private int seen = -100, advanced = -100;
    public SignEditData Shown = SignEditData.None;   // (as it's got to; Elbow: the older pull, eased out once it's moved)
    public float Share, Body;                        // (how much the arm's from the table; how much the upper body helps)
    public int Frame = -100;
    // (where an edit really ends up - in reach - and the one that's for)
    public Vector3 Goal, GoalOf = new(float.NaN);
    public bool Solved, First;
    public Vector3 Elbow;                            // (its way off the shoulder as shown)
    public int ElbowFrame = -100;
    public SignEditData Usual = SignEditData.None;   // (a sign's own default edit - and which sign that's for)
    public string? UsualOf;

    public void Afresh() { Arm.Reset(); Solved = false; First = true; Share = Body = 0; }

    // The body and its rig stay on the game thread. A change of either retires even an answer already in flight.
    internal bool Follow(Body body, float outward, in ArmGuideGoal goal, bool due, float dt) {
        var changed = owner != body || rig != body.Rig || side != outward;
        if(changed || renderFrame - seen > 5) {
            if(changed && owner != null) Elbow = default;
            (owner, rig, side) = (body, body.Rig, outward);
            Arm.Reset();
            Solved = false;
        }
        seen = renderFrame;
        if(Solved && (advanced == renderFrame || !due)) return true;
        if(!HandPlace.Step(Arm, goal, dt).Found) return false;
        (advanced, Solved) = (renderFrame, true);
        return true;
    }

    /// <summary>An edit's move as it's really taken: dragged on from there, not from out of reach.</summary>
    public Vector3 Taken(Vector3 move) => GoalOf == move && Vector3.Distance(Goal, move) > .004f ? Goal : move;
}

/// <summary>An arm as worked out: the elbow's way off the shoulder (model space), the collarbone's turn (in the chest's frame),
/// the upper body's twist, lean, side (radians).</summary>
internal readonly record struct PlacedPose(Vector3 Elbow, Quaternion Collar, Vector3 Body);

/// <summary>A hand moved by its handle - a sign's, a toy's: the hand goes just where it's put and turned just as it's turned; the
/// elbow, the collarbone and the upper body follow the guide.</summary>
internal sealed class PlacedHands(HandFrame handFrame, Action<nint, BoneSet> NoteLowered) {
    // The game poses bodies sixty times a second, whatever the screen draws. What's only for others to see, or hangs on a
    // body, is moved on at that pace too.
    internal bool tick60 = true;
    internal float tick60Dt = 1 / 60f;   // (since the one before)

    private float tick60Due, tick60Since;

    /// <summary>(Each frame, once) is this frame one of the sixty a second.</summary>
    internal void Tick60(float dt) {
        const float step = 1 / 60f;
        tick60Due += dt;
        tick60Since += dt;
        tick60 = tick60Due >= step - .002f;   // (a screen at 60 itself: every frame, a little early or late)
        if(!tick60) return;
        tick60Dt = MathF.Min(tick60Since, .1f);
        tick60Since = 0;
        tick60Due = Math.Clamp(tick60Due - step, -.001f, step / 2);
    }
    // (the table's arm is the left one: a way in the chest's frame to it and back, the right mirrored)
    internal static Vector3 OwnSide(Vector3 v, float outward) => outward > 0 ? v : MotionMirror.Position(v);
    internal static Quaternion OwnSide(Quaternion q, float outward) => outward > 0 ? q : MotionMirror.Rotation(q);

    /// <summary>How far off the shoulder a hand goes, in arm lengths: a little further with the upper body leaning after it.</summary>
    internal static float ReachMost(PlacedHand h) => .97f + .08f * h.Body;

    /// <summary>A hand's edit as it's shown this frame: right where it's been put, as far as the arm goes - only the corners of
    /// a jump (a reset, a pair's word of it) taken off. <paramref name="wrist"/>: the hand with no edit on it, in the chest's
    /// frame off the shoulder (arm lengths) - with its turn on it, if that's round something else than the wrist.</summary>
    internal void EaseEdit(PlacedHand h, SignEditData want, Vector3 wrist) {
        var fresh = renderFrame - h.Frame > 5;
        h.Frame = renderFrame;
        if(fresh) h.Afresh();
        var to = wrist + want.Move;
        var near = ArmPlacer.Within(default, to, ReachMost(h));
        h.Goal = want.Move == Vector3.Zero || near == to ? want.Move : near - wrist;
        h.GoalOf = want.Move;
        var k = fresh ? 1 : 1 - MathF.Exp(-Math.Clamp(lastDt, 0, .1f) * 30);
        var move = Vector3.Lerp(h.Shown.Move, h.Goal, k);
        if(h.Goal == Vector3.Zero && move.LengthSquared() < 1e-8f) move = Vector3.Zero;
        h.Shown = new SignEditData(move, fresh ? want.Turn : MotionMath.Slerp(h.Shown.Turn, want.Turn, k), Vector3.Lerp(h.Shown.Elbow, want.Elbow, k),
            MathF.Abs(SwingWrap(want.Swing - h.Shown.Swing)) < 1e-4f ? want.Swing : SwingBetween(h.Shown.Swing, want.Swing, k));
    }

    /// <summary>How much of an edit is a hand moved off its usual place: none - the arm as the sign has it; all - the table's.</summary>
    internal static float MovedShare(SignEditData edit, SignEditData usual) {
        var turned = 2 * MathF.Acos(Math.Clamp(MathF.Abs(Quaternion.Dot(edit.Turn, usual.Turn)), 0, 1));
        return MotionMath.SmoothStep(Math.Clamp(MathF.Max(Vector3.Distance(edit.Move, usual.Move) / .22f, turned / (45 * MathF.PI / 180)), 0, 1));
    }

    internal void EaseShare(PlacedHand h, float share, bool bodyFree) {
        var step = Math.Clamp(lastDt, 0, .1f);
        h.Share = h.First ? share : Math.Clamp(share, h.Share - step / .25f, h.Share + step / .25f);
        h.First = false;
        h.Body = MathF.Min(h.Share, Math.Clamp(bodyFree ? h.Share : 0, h.Body - step / .35f, h.Body + step / .35f));
        if(h.Share <= 0) { h.Arm.Reset(); h.Solved = false; }
    }

    /// <summary>The arm for a hand there (model space), eased on from last frame's.</summary>
    internal PlacedPose? PlaceHand(PlacedHand h, Body body, Vector3 shoulder, Vector3 wrist, Vector3 fingers, Vector3 palm, Quaternion heading, float length, float outward, bool everyFrame) {
        if(length < .01f) return null;
        var toChest = Quaternion.Inverse(heading);
        Vector3 Own(Vector3 v) => OwnSide(Vector3.Transform(v, toChest), outward);
        Vector3 Model(Vector3 v) => Vector3.Transform(OwnSide(v, outward), heading);
        Vector3 f = Own(SafeNormal(fingers, Vector3.UnitZ)), n = Own(SafeNormal(palm, -Vector3.UnitX));
        var goal = HandPlace.Goal(HandPlace.Shoulder + Own(wrist - shoulder) * (HandPlace.Arm / length), f, n);
        if(!float.IsFinite(goal.Grip.LengthSquared() + f.LengthSquared() + n.LengthSquared())) return null;
        if(!h.Follow(body, outward, goal, everyFrame || tick60, Math.Clamp(everyFrame ? lastDt : tick60Dt, .0005f, .1f))) return null;
        var q = h.Arm.Now;
        var p = HandPlace.Guide.Pose(q);
        if(!float.IsFinite(p.Grip.LengthSquared())) { h.Arm.Reset(); h.Solved = false; return null; }
        // (the elbow's way, never faster than an elbow goes: by the body the easiest one can flip from one step to the next)
        var way = Vector3.Normalize(p.Elbow - p.Shoulder);
        if(renderFrame - h.ElbowFrame <= 5 && h.Elbow != Vector3.Zero)
            way = MotionMath.EaseWay(h.Elbow, way, float.PositiveInfinity, 7, Vector3.UnitZ, MathF.Max(lastDt, .0005f));
        (h.Elbow, h.ElbowFrame) = (way, renderFrame);
        return new PlacedPose(Model(way),
            ArmGuide.Collar(q, outward > 0 ? MotionSide.Left : MotionSide.Right),
            new Vector3(q[ArmGuide.Twist], q[ArmGuide.Lean], q[ArmGuide.Side]));
    }

    /// <summary>The elbow's way between two, round the line from the shoulder to the hand.</summary>
    internal static Vector3 ElbowBetween(Vector3 a, Vector3 b, Vector3 reach, float share) => ArmPlacer.BetweenPoles(a, b, reach, share);

    /// <summary>What an arm's pose moved, noted for what comes after it this frame: the arm's its own, the rest of the body turned
    /// under it - the other hand starts from there.</summary>
    internal unsafe void NotePlaced(nint actor, Body body, hkaPose* pose, int top, BoneSet touched, bool turned) {
        var posedNow = handFrame.Claim(actor);
        if(!turned) { posedNow.UnionWith(touched); return; }
        NoteLowered(actor, touched);
        foreach(var index in Subtree(body, pose, top)) if(touched.Contains(index)) posedNow.Add(index);
    }
}
