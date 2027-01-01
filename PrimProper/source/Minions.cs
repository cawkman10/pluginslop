using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;
using CharacterStruct = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using GameObjectStruct = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;
using static GrabbySlappy.Tumbling;

namespace GrabbySlappy;

/// <summary>What a pair says of their minion ("mnh"): held or not, how, and the last throw.</summary>
internal sealed class MinionSide {
    public bool On;
    public int Way, Throw;
    public Vector3 Tune, To;             // (Tune: higher, further out, turned)
    public double Since;
}

/// <summary>Your minion in your arms or on your head, and thrown; and your pairs', as they say. Only where it's drawn: the game's own minion stays where the game has
/// it, and that's where it goes back to. The arms are the ones that hold hands (PeopleHands.Join).</summary>
internal sealed class Minions(Settings config, Pairs pairs, PeopleHands touches, Props props, Func<nint, int, bool> freeHand, Func<int, bool> phoneIn, TumbleMap map, Action save) {
    internal const int Arms = 0, Head = 1;
    internal static readonly string[] Ways = ["In your arms", "On your head"];
    internal const float Far = 14;
    private const float Lob = 1.2f, LetsGo = .46f, SwingOver = .60f, Hops = .42f;
    private enum Phase { Up, Held, Swing, Fly, Rest, Back, Down }

    /// <summary>One that's held, in the air or on its way back.</summary>
    private sealed class Hold {
        public nint Owner, Minion;
        public uint OwnerIs, MinionIs;
        public bool Here => Presence.Has(Owner) && Presence.Has(Minion) && Presence.Number(Owner) == OwnerIs && Presence.Number(Minion) == MinionIs;
        public Phase Now;
        public float T;
        public bool Wanted;
        public int Way, Throw;
        public Vector3 Tune, To;
        public readonly LeanHand?[] Hands = new LeanHand?[2];
        public ushort Anim;
        public float High = .35f, Wide = .12f, Deep = .12f; public bool Measured;    // (metres, as it's drawn: its height, half its width and depth)
        public float Lift;                                                           // (how far over its spot the game draws it)
        public Vector3 At, From; public Quaternion Turn = Quaternion.Identity, FromTurn = Quaternion.Identity;   // (its feet)
        public Vector3 Middle, Speed, SpinOn; public float Spun; public int Bounced;
        public double FullSince = -1;
    }

    private readonly Dictionary<nint, Hold> held = ByAddress.Map<Hold>();   // (by whose it is)
    private bool on, aims, shown;
    private int throws = Random.Shared.Next(1, 1 << 20);
    private Vector3 to;
    private double since, aimsSince;
    private static double Now => clock.Elapsed.TotalSeconds;

    internal bool Any => on || held.Count > 0;
    internal bool Holding => on;
    internal bool Aiming => aims;
    internal string? Who() => on ? config.MinionWay == Head ? "on your head" : "in your arms" : null;
    private Vector3 MyTune => new(config.MinionUp, config.MinionOut, config.MinionTurn);

    private static void Say(string what) => Chat.Print("[Prim & Proper] " + what);

    // ---------------------------------------------------------------- asked for

    internal void Command(string rest) {
        switch(rest.Trim().ToLowerInvariant()) {
            case "": Toggle(); return;
            case "arms" or "hold": Take(Arms); return;
            case "head": Take(Head); return;
            case "throw": Aim(); return;
            case "down" or "drop" or "stop": PutDown(); return;
            default: Say("/proper minion, then arms, head, throw or down."); return;
        }
    }
    internal void Toggle() { if(on) PutDown(); else Take(config.MinionWay); }

    internal void Take(int way) {
        if(!config.Enabled) { Say("The plugin is disabled."); return; }
        if(SelfActor() is not { } me) return;
        if(PassedOut.Me) { Say("You're passed out."); return; }
        if(MinionOf(me.Address) == 0) { Say("You don't have a minion out."); return; }
        if(way == Arms && !Usable(me.Address, 0, null) && !Usable(me.Address, 1, null)) { Say("Your hands are full."); return; }
        if(config.MinionWay != way) { config.MinionWay = way; save(); }
        if(!on) since = Now;
        (on, window.IsOpen) = (true, true);
    }
    internal void PutDown() => (on, aims) = (false, false);
    /// <summary>Thrown where you click next. Again: never mind.</summary>
    internal void Aim() {
        if(aims) { aims = false; return; }
        if(!on) Take(config.MinionWay);
        if(on) (aims, aimsSince) = (true, Now);
    }

    private Dalamud.Interface.Windowing.Window window = null!;
    internal Dalamud.Interface.Windowing.Window Shows(Dalamud.Interface.Windowing.Window its) => window = its;

    // ---------------------------------------------------------------- the UI, every frame

    internal void Update() {
        if(!config.Enabled || BetweenAreas) { Clear(all: !config.Enabled); return; }
        foreach(var h in held.Values) h.Wanted = false;
        if(SelfActor() is { } me) {
            if(on && (PassedOut.Me || SelfRiding())) PutDown();
            if(on || held.ContainsKey(me.Address)) Wants(me.Address, on, config.MinionWay, MyTune, throws, to, since, true);
        }
        foreach(var remote in pairs.All) {
            var m = remote.Minion;
            if(remote.Owner != 0 && (m.On || held.ContainsKey(remote.Owner))) Wants(remote.Owner, m.On, m.Way, m.Tune, m.Throw, m.To, m.Since, false);
        }
        if(held.Count == 0) return;
        var dt = Math.Clamp(lastDt, 0, .1f);
        using var lent = Spare.List(held, out var now);
        foreach(var (owner, h) in now) {
            if(!h.Here) { LetGoOf(h); held.Remove(owner); continue; }
            if(!h.Wanted && h.Now is Phase.Up or Phase.Held) Goes(h, Phase.Down);
            Step(h, dt);
        }
    }

    private void Wants(nint owner, bool wants, int way, Vector3 tune, int thrown, Vector3 where, double from, bool mine) {
        if(!held.TryGetValue(owner, out var h)) {
            if(!wants || !Presence.Has(owner) || MinionOf(owner) is not (not 0 and var minion) || Mounted(owner)) return;
            h = new Hold { Owner = owner, Minion = minion, OwnerIs = Presence.Number(owner), MinionIs = Presence.Number(minion), Way = way, Tune = tune, Throw = thrown };
            if(!Measure(h) || !Game(h, out h.At, out h.Turn)) return;
            held[owner] = h;
            // (had already, and only now in sight, or drawn anew: in their arms at once)
            Goes(h, Now - from < .5 ? Phase.Up : Phase.Held);
        }
        h.Tune = tune;
        h.Wanted = wants;
        if(thrown != h.Throw) {
            h.Throw = thrown;
            if(h.Now is Phase.Up or Phase.Held && Root(owner, out var at, out _, out _) && Vector3.Distance(at, where) < Far * 1.6f) { h.To = where; h.Way = way; Goes(h, Phase.Swing); return; }
        }
        if(!wants) return;
        // (picked up again on its way back; over to the other way of holding it)
        if(h.Now is Phase.Rest or Phase.Back or Phase.Down || h.Now is Phase.Up or Phase.Held && h.Way != way) { h.Way = way; Goes(h, Phase.Up); }
        if(!mine) return;
        // (both hands taken by something else for a while)
        if(h.Way == Head || h.Now != Phase.Held || h.Hands[0] != null || h.Hands[1] != null) h.FullSince = -1;
        else if(h.FullSince < 0) h.FullSince = Now;
        else if(Now - h.FullSince > 1) { PutDown(); Say("Your hands are full, so your minion's back down."); }
    }

    private static void Goes(Hold h, Phase to) => (h.Now, h.T, h.From, h.FromTurn) = (to, 0, h.At, h.Turn);

    private void Step(Hold h, float dt) {
        h.T += dt;
        h.Anim = HeldLoop.Sits(h.Minion, h.Anim, LedAnimation.Idle);   // (it'd run on the spot as you walk)
        switch(h.Now) {
            case Phase.Up when h.T >= .5f: Goes(h, Phase.Held); break;
            case Phase.Swing when h.T >= LetsGo:
                h.Middle = h.At + Vector3.Transform(Vector3.UnitY, h.Turn) * (h.High / 2);
                h.Speed = RpThrowSpeed(h.Middle, h.To + Vector3.UnitY * Round(h), Lob);
                h.SpinOn = SafeNormal(Vector3.Cross(Vector3.UnitY, Horizontal(h.Speed)), Vector3.UnitX);
                (h.Spun, h.Bounced) = (0, 0);
                Goes(h, Phase.Fly);
                break;
            case Phase.Fly: Fly(h, dt); break;
            case Phase.Rest:
                var flat = Quaternion.CreateFromAxisAngle(Vector3.UnitY, Yaw(h.FromTurn));
                h.Turn = Quaternion.Slerp(h.FromTurn, flat, SmoothStep(Math.Clamp(h.T / .35f, 0, 1)));
                h.At = Vector3.Lerp(h.From, h.To, SmoothStep(Math.Clamp(h.T / .25f, 0, 1)));
                if(h.T > 1.3f) Goes(h, Phase.Back);
                break;
            case Phase.Back: Back(h, dt); break;
            case Phase.Down when h.T >= .45f: LetGoOf(h); held.Remove(h.Owner); break;
        }
    }

    /// <summary>How far its middle stays off what it hits.</summary>
    private static float Round(Hold h) => Math.Clamp(h.High / 2, .06f, .35f);

    private void Fly(Hold h, float dt) {
        for(var left = dt; left > 1e-5f;) {
            var step = MathF.Min(left, 1 / 60f); left -= step;
            if(Flies(ref h.Middle, ref h.Speed, Round(h), step) is not { } hit) continue;
            h.Bounced++;
            h.SpinOn *= .5f;
            // (flat enough to stand on, and it's lost its swing, or it's rolled long enough)
            if(hit.Normal.Y > .6f && (h.Bounced >= 3 || h.Speed.Length() < 1.2f)) {
                Tumbles();
                h.To = hit.At;
                Goes(h, Phase.Rest);
                return;
            }
        }
        h.Spun += dt * 9 * h.SpinOn.Length();
        Tumbles();
        // (off an edge, or nothing there to land on)
        if(h.T > 6 || Root(h.Owner, out var at, out _, out _) && at.Y - h.Middle.Y > 30) { LetGoOf(h); held.Remove(h.Owner); }

        void Tumbles() {
            var yaw = Quaternion.CreateFromAxisAngle(Vector3.UnitY, Yaw(h.FromTurn));
            h.Turn = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(SafeNormal(h.SpinOn, Vector3.UnitX), h.Spun) * yaw);
            h.At = h.Middle - Vector3.Transform(Vector3.UnitY, h.Turn) * (h.High / 2);
        }
    }

    /// <summary>A moment further through the air, and off what's in the way. Null: nothing was.</summary>
    private (Vector3 At, Vector3 Normal)? Flies(ref Vector3 middle, ref Vector3 speed, float round, float dt) {
        speed = (speed - Vector3.UnitY * (9.81f * dt)) * MathF.Exp(-.08f * dt);
        var go = speed * dt; var far = go.Length();
        if(far < 1e-5f || map.Hits(middle, go / far, far + round) is not { } hit || Vector3.Dot(hit.Normal, go) >= 0) { middle += go; return null; }
        middle = hit.At + hit.Normal * round;
        var into = Vector3.Dot(speed, hit.Normal);
        speed = (speed - hit.Normal * into) * .35f - hit.Normal * (into * .35f);
        return hit;
    }

    /// <summary>Hopping back to where the game has it, beside them.</summary>
    private void Back(Hold h, float dt) {
        if(!Game(h, out var home, out _)) return;
        var way = Horizontal(home - h.From); var far = way.Length();
        if(far < .3f || h.T > 12) { h.At = h.From; Goes(h, Phase.Down); return; }
        way /= far;
        h.From += way * MathF.Min(far, (4 + far * 1.2f) * dt);
        var ground = map.Hits(h.From + Vector3.UnitY * 1.2f, -Vector3.UnitY, 4)?.At.Y ?? home.Y;
        h.From.Y += (ground - h.From.Y) * (1 - MathF.Exp(-dt * 14));
        h.Turn = Quaternion.Slerp(h.Turn, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(way.X, way.Z)), 1 - MathF.Exp(-dt * 10));
        h.At = h.From + Vector3.UnitY * (MathF.Abs(MathF.Sin(h.T * MathF.PI / Hops)) * .2f);
    }

    private static float Yaw(Quaternion q) { var f = Vector3.Transform(Vector3.UnitZ, q); return MathF.Atan2(f.X, f.Z); }

    // ---------------------------------------------------------------- where it's held

    /// <summary>Whoever holds it, as they're posed now: between the collarbones, which way their chest faces, their left, how long an arm is.</summary>
    private readonly record struct Chest(Vector3 At, Vector3 Ahead, Vector3 Left, float Arm);

    private static unsafe bool ChestOf(nint who, out Chest chest) {
        chest = default;
        var pose = Pose(who, out _);
        if(pose == null || !Root(who, out var at, out var turn, out var scale)) return false;
        var body = BodyFor(who);
        if(!Read(pose, BoneIndex(body, pose, "j_sako_l"), out var l, out _) || !Read(pose, BoneIndex(body, pose, "j_sako_r"), out var r, out _) ||
           !Read(pose, BoneIndex(body, pose, "j_ude_a_l"), out var upper, out _) || !Read(pose, BoneIndex(body, pose, "j_ude_b_l"), out var elbow, out _) || !Read(pose, BoneIndex(body, pose, "j_te_l"), out var wrist, out _)) return false;
        var left = SafeNormal(Horizontal(Vector3.Transform(l - r, turn)), Vector3.Transform(Vector3.UnitX, turn));
        var arm = (Vector3.Distance(upper, elbow) + Vector3.Distance(elbow, wrist)) * scale.Y;
        chest = new(at + Vector3.Transform((l + r) / 2 * scale, turn), Vector3.Cross(left, Vector3.UnitY), left, arm);
        return arm > .02f && float.IsFinite(chest.At.LengthSquared());
    }

    /// <summary>In the crook of the arm, or on top of the head.</summary>
    private static bool Rests(Hold h, in Chest c, out Vector3 at, out Quaternion turn) {
        if(h.Way == Head) return OnHead(h, out at, out turn);
        var (s, k) = MathF.SinCos(h.Tune.Z);
        var deep = MathF.Abs(k) * h.Deep + MathF.Abs(s) * h.Wide;
        var low = .54f * c.Arm + Math.Clamp(h.High - .7f * c.Arm, 0, .6f * c.Arm) * .6f;
        at = c.At + c.Ahead * (.31f * c.Arm + deep + h.Tune.Y) + Vector3.UnitY * (h.Tune.X - low);
        turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(c.Ahead.X, c.Ahead.Z) + h.Tune.Z);
        return true;
    }

    private static unsafe bool OnHead(Hold h, out Vector3 at, out Quaternion turn) {
        (at, turn) = (default, Quaternion.Identity);
        var pose = Pose(h.Owner, out _);
        if(pose == null || !Root(h.Owner, out var root, out var faces, out var scale)) return false;
        var bone = BoneIndex(BodyFor(h.Owner), pose, "j_kao");
        if(!Read(pose, bone, out var head, out var now)) return false;
        var rest = RestTransform(pose, bone);
        // (how the head's turned from how it stands at rest: straight up, looking ahead)
        var by = Quaternion.Normalize(faces * now * Quaternion.Conjugate(rest.Turn));
        var high = rest.At.Y * (DrawnLalafell(h.Owner) ? .235f : .095f) * scale.Y;
        at = root + Vector3.Transform(head * scale, faces) + Vector3.Transform(new Vector3(0, high + h.Tune.X, h.Tune.Y), by);
        turn = Quaternion.Normalize(by * Quaternion.CreateFromAxisAngle(Vector3.UnitY, h.Tune.Z));
        return float.IsFinite(at.LengthSquared() + turn.W);
    }

    /// <summary>Thrown with both hands: back first, then out, the way it's to go.</summary>
    private static bool Swings(Hold h, in Chest c, out Vector3 at, out Quaternion turn) {
        if(!Rests(h, c, out at, out turn)) return false;
        var way = SafeNormal(Horizontal(h.To - c.At), c.Ahead);
        var over = h.Way == Head;
        var half = Vector3.UnitY * (h.High / 2);
        var back = c.At + (over ? c.Ahead * (.25f * c.Arm) + Vector3.UnitY * (.95f * c.Arm) : c.Ahead * (.45f * c.Arm + h.Deep) - Vector3.UnitY * (.75f * c.Arm)) - half;
        var out_ = c.At + way * (.85f * c.Arm + h.Deep * .5f) + Vector3.UnitY * ((over ? .35f : .05f) * c.Arm) - half;
        float a = SmoothStep(Math.Clamp(h.T / .28f, 0, 1)), b = Math.Clamp((h.T - .28f) / (LetsGo - .28f), 0, 1);
        at = Vector3.Lerp(Vector3.Lerp(at, back, a), out_, b * b);
        turn = Quaternion.Slerp(turn, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(way.X, way.Z)), a);
        return true;
    }

    private bool Usable(nint who, int side, LeanHand? mine) =>
        (touches.HandOf(who, side) is not { Going: false } has || has == mine) && !touches.Taken(who, side) && props.Has(who, side) == null &&
        // (yours, on it already: that alone makes it a hand that isn't free)
        (SelfActor()?.Address != who || (mine is { Going: false } && touches.HandOf(who, side) == mine ? !phoneIn(side) : freeHand(who, side)));

    // (closed round it: LeanFingers)
    private static readonly float[] Under = { 10, 8, 20, 24, 8, 22, 26, 10, 24, 28, 12, 26, 32 }, Beside = { 16, 12, 28, 30, 12, 30, 32, 14, 32, 34, 16, 34, 38 };

    /// <summary>(The bone update, before the arms) the hands on it, as it's held now.</summary>
    internal void Hands() {
        foreach(var h in held.Values) {
            if(!h.Here) continue;
            var swings = h.Now == Phase.Swing;
            if(!(swings || h.Way == Arms && h.Now is Phase.Up or Phase.Held && h.Way == Arms) || !ChestOf(h.Owner, out var c) || !(swings ? Swings(h, c, out var at, out _) : Rests(h, c, out at, out _))) { Free(h); continue; }
            bool l = Usable(h.Owner, 0, h.Hands[0]), r = Usable(h.Owner, 1, h.Hands[1]);
            var wide = MathF.Min(h.Wide, .5f * c.Arm);
            for(var side = 0; side < 2; side++) {
                if(!(side == 0 ? l : r)) { Free(h, side); continue; }
                var out_ = side == 0 ? c.Left : -c.Left;
                var hand = Take(h, side);
                if(swings) hand.Hold(at + Vector3.UnitY * (h.High * .4f) + out_ * wide, out_, SafeNormal(c.Ahead + Vector3.UnitY * .5f, c.Ahead), Beside);
                // (the left one under it, the other one round it. Only one free: that's under it)
                else if(side == 0 || !l) hand.Hold(at + out_ * (wide * .25f), SafeNormal(-Vector3.UnitY + c.Ahead * .15f, -Vector3.UnitY), SafeNormal(-out_ + c.Ahead * .35f, -out_), Under);
                else hand.Hold(at + Vector3.UnitY * MathF.Min(h.High * .45f, .5f * c.Arm) + out_ * wide + c.Ahead * (h.Deep * .2f), SafeNormal(out_ + c.Ahead * .35f, out_), SafeNormal(c.Ahead - out_ * .35f + Vector3.UnitY * .25f, c.Ahead), Beside);
            }
        }
    }

    private LeanHand Take(Hold h, int side) {
        var hand = h.Hands[side];
        if(hand is { Going: false } && touches.HandOf(h.Owner, side) == hand) return hand;
        h.Hands[side] = hand = new LeanHand();
        touches.Join(h.Owner, side, h.Minion, TouchSpots.HandZone(side), hand);
        return hand;
    }
    private static void Free(Hold h) { Free(h, 0); Free(h, 1); }
    private static void Free(Hold h, int side) { h.Hands[side]?.LetGo(); h.Hands[side] = null; }

    // ---------------------------------------------------------------- where it's drawn

    /// <summary>(The bone update, last, and in the frames between) it's drawn there, as they're posed by now.</summary>
    internal void Place() {
        foreach(var h in held.Values) {
            if(!h.Here) continue;
            switch(h.Now) {
                case Phase.Up or Phase.Held or Phase.Swing:
                    if(!ChestOf(h.Owner, out var c) || !(h.Now == Phase.Swing ? Swings(h, c, out var at, out var turn) : Rests(h, c, out at, out turn))) continue;
                    if(h.Now == Phase.Up) Hop(h, at, turn, .5f, out at, out turn);
                    (h.At, h.Turn) = (at, turn);
                    break;
                case Phase.Down:
                    if(!Game(h, out var home, out var faces)) continue;
                    Hop(h, home, faces, .45f, out h.At, out h.Turn);
                    break;
            }
            Draw(h.Minion, h.At, h.Turn);
        }
    }

    private static void Hop(Hold h, Vector3 to, Quaternion faces, float takes, out Vector3 at, out Quaternion turn) {
        var t = Math.Clamp(h.T / takes, 0, 1); var k = SmoothStep(t);
        at = Vector3.Lerp(h.From, to, k) + Vector3.UnitY * (MathF.Sin(t * MathF.PI) * MathF.Min(.18f, .05f + .3f * Vector3.Distance(h.From, to)));
        turn = Quaternion.Slerp(h.FromTurn, faces, k);
    }

    /// <summary>Whose minion that is. Your copy's in GPose: the copy of yours.</summary>
    private static unsafe nint MinionOf(nint who) {
        var c = CharacterAt(who);
        if(c == null) return 0;
        var its = (nint)c->CompanionData.CompanionObject;
        if(!Moment.GPosing) return Shown(its) ? its : 0;
        if(Shown(its) && ObjectPlace(its) >= 200) return its;
        var (near, found) = (9f, (nint)0);
        foreach(var one in Objects)
            if(one.ObjectIndex is >= 200 and < 249 && Shown(one.Address) && Vector3.DistanceSquared(one.Position, c->GameObject.Position) is var far && far < near) (near, found) = (far, one.Address);
        return found;
    }
    private static unsafe bool Shown(nint actor) { var o = ObjectAt(actor); return o != null && o->ObjectKind == FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectKind.Companion && o->DrawObject != null; }

    /// <summary>Where the game has it.</summary>
    private static unsafe bool Game(Hold h, out Vector3 at, out Quaternion turn) {
        (at, turn) = (default, Quaternion.Identity);
        var o = ObjectAt(h.Minion);
        if(o == null) return false;
        at = (Vector3)o->Position + Vector3.UnitY * h.Lift;
        turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, o->Rotation);
        return float.IsFinite(at.LengthSquared() + turn.W);
    }

    private static unsafe void Draw(nint minion, Vector3 at, Quaternion turn) {
        if(!float.IsFinite(at.LengthSquared() + turn.LengthSquared())) return;
        var o = ObjectAt(minion);
        if(o == null || o->DrawObject == null) return;
        o->DrawObject->Object.Position = at;
        o->DrawObject->Object.Rotation = turn;
        if(MinionPose(minion, out var skeleton) == null || skeleton == null) return;
        skeleton->Transform.Position = at;
        skeleton->Transform.Rotation = turn;
    }

    /// <summary>How big it is, by its bones, as it stands there. False: it isn't there to be seen yet.</summary>
    private static unsafe bool Measure(Hold h) {
        var pose = MinionPose(h.Minion, out Skeleton* skeleton);
        var o = ObjectAt(h.Minion);
        if(pose == null || skeleton == null || o == null || o->DrawObject == null) return false;
        h.Lift = Math.Clamp(o->DrawObject->Object.Position.Y - o->Position.Y, -.5f, 2);
        Vector3 least = new(float.MaxValue), most = new(float.MinValue);
        for(var i = 0; i < pose->Skeleton->Bones.Length; i++) {
            // (the root's on the floor, whatever else is in the air)
            if(pose->Skeleton->Bones[i].Name.String is not { } name || name.StartsWith("n_", StringComparison.Ordinal) || !PeekModel(pose, i, out var b)) continue;
            var at = ToVector(b.Translation);
            (least, most) = (Vector3.Min(least, at), Vector3.Max(most, at));
        }
        var scale = (Vector3)skeleton->Transform.Scale;
        var size = (most - least) * scale;
        if(!float.IsFinite(size.LengthSquared()) || size.Y < .01f) return true;   // (one bone, or none: as big as most of them)
        // (the skin's a little way out from the bones, wings and tails don't count for much)
        h.High = Math.Clamp(most.Y * scale.Y + .05f, .12f, 1.6f);
        h.Wide = Math.Clamp(size.X / 2 * .55f + .02f, .05f, MathF.Min(.28f, h.High * .45f));
        h.Deep = Math.Clamp(size.Z / 2 * .7f + .02f, .05f, MathF.Min(.28f, h.High * .45f));
        return true;
    }

    /// <summary>The game's again, where the game has it.</summary>
    private static void LetGoOf(Hold h) {
        Free(h);
        if(!Presence.Has(h.Minion) || Presence.Number(h.Minion) != h.MinionIs) return;
        h.Anim = HeldLoop.Up(h.Minion, h.Anim);
        if(Game(h, out var at, out var turn)) Draw(h.Minion, at, turn);
    }

    /// <param name="all">...and not picked up again by itself (between areas: it is).</param>
    internal void Clear(bool all) {
        foreach(var h in held.Values) LetGoOf(h);
        held.Clear();
        aims = false;
        if(all) on = false;
    }
    internal void Clear() => Clear(true);

    // ---------------------------------------------------------------- aimed

    /// <summary>(Drawing) aiming: where it comes down. A click, and off it goes.</summary>
    internal void Aims(MouseOwner mouse) {
        if(!aims) return;
        if(!on || SelfActor() is not { } me || !held.TryGetValue(me.Address, out var h) || ImGui.IsMouseClicked(ImGuiMouseButton.Right) || ImGui.IsKeyPressed(ImGuiKey.Escape)) { aims = false; return; }
        if(h.Now is not (Phase.Held or Phase.Up) || ImGui.IsWindowHovered(ImGuiHoveredFlags.AnyWindow | ImGuiHoveredFlags.AllowWhenBlockedByPopup)) return;
        ImGui.SetNextFrameWantCaptureMouse(true);
        mouse.BlockGrab();
        if(!ChestOf(me.Address, out var c) || !Root(me.Address, out var at, out _, out _) || !LeanPicker.MouseRay(ImGui.GetMousePos(), out var camera, out var way)) return;
        var there = map.Hits(camera, way, 60)?.At ?? camera + way * 30;
        var flat = Horizontal(there - at); var far = flat.Length();
        // (further than that: as far as it goes, that way)
        if(far > Far) { var end = at + flat / far * Far; there = map.Hits(end with { Y = MathF.Max(at.Y, there.Y) + 2.5f }, -Vector3.UnitY, 30)?.At ?? end with { Y = at.Y }; }
        var (lands, up, hit) = Lands(h, c, there);
        var why = far < .8f ? "Too close." : Vector3.Dot(SafeNormal(flat, c.Ahead), c.Ahead) < -.2f ? "That's behind you." : hit ? null : "Nothing there to land on.";
        Throwing.RpLandMark(ImGui.GetForegroundDrawList(), lands, up, why == null, false, h.Wide + .08f);
        PluginTip.Show("Throw your minion", why, ("Throw", "LMB"), ("Never mind", "RMB"));
        if(why != null || Now - aimsSince < .15 || h.Now != Phase.Held || !ImGui.IsMouseClicked(ImGuiMouseButton.Left)) return;
        ThrowTo(there);
    }

    internal void ThrowTo(Vector3 there) => (to, throws, on, aims) = (there, throws % (1 << 24) + 1, false, false);

    /// <summary>Just as it'll fly: what it comes down on first.</summary>
    private (Vector3 At, Vector3 Normal, bool Hit) Lands(Hold h, in Chest c, Vector3 there) {
        var middle = c.At + SafeNormal(Horizontal(there - c.At), c.Ahead) * (.85f * c.Arm + h.Deep * .5f) + Vector3.UnitY * ((h.Way == Head ? .35f : .05f) * c.Arm);
        var speed = RpThrowSpeed(middle, there + Vector3.UnitY * Round(h), Lob);
        for(var i = 0; i < 90; i++) if(Flies(ref middle, ref speed, Round(h), 1 / 30f) is { } hit) return (hit.At, hit.Normal, true);
        return (there, Vector3.UnitY, false);
    }

    // ---------------------------------------------------------------- what pairs are told, and tell

    private double thrownAt = -100; private int said;
    /// <summary>"mnh": held or not, how, moved by how much, which throw it is and where to. An original doesn't know the word, and leaves it.</summary>
    internal string State() {
        if(throws != said) { (said, thrownAt) = (throws, shown ? Now : -100); shown = true; }
        var flies = Now - thrownAt < 4;
        if(!on && !flies) return string.Empty;
        var t = MyTune;
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $",\"mnh\":[{(on ? 1 : 0)},{config.MinionWay},{t.X:0.###},{t.Y:0.###},{t.Z:0.###},{throws}{(flies ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $",{to.X:0.##},{to.Y:0.##},{to.Z:0.##}") : string.Empty)}]");
    }

    internal static void Receive(RemotePlayer remote, JsonElement d) {
        var side = remote.Minion;
        Span<float> v = stackalloc float[9];
        v.Clear();
        if(!d.Says("mnh", out var said) || said.ValueKind != JsonValueKind.Array || said.GetArrayLength() is not (>= 6 and var many)) { side.On = false; return; }
        for(var i = 0; i < Math.Min(many, 9); i++) if(!said[i].NumSingle(out v[i]) || !float.IsFinite(v[i])) { side.On = false; return; }
        if(v[0] > .5f && !side.On) side.Since = Now;
        side.On = v[0] > .5f;
        side.Way = v[1] > .5f ? Head : Arms;
        side.Tune = new(Math.Clamp(v[2], -Most, Most), Math.Clamp(v[3], -Most, Most), Math.Clamp(v[4], -MathF.PI, MathF.PI));
        // (a throw that says where to; one that was over before they came into sight isn't shown)
        if(many >= 9) side.To = new(v[6], v[7], v[8]);
        side.Throw = (int)v[5];
    }
    internal const float Most = .4f;
}
