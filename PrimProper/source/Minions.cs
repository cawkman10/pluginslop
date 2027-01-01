using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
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
    public Vector4 HandsAt;              // (the left hand higher, further out to its side; the right one)
    public string Whom = string.Empty;   // (thrown at somebody: who)
    public double Since;
}

/// <summary>Your minion in your arms or on your head, and thrown; and your pairs', as they say. Only where it's drawn: the game's own minion stays where the game has
/// it, and that's where it goes back to. The arms are the ones that hold hands (PeopleHands.Join).</summary>
internal sealed class Minions(Settings config, Pairs pairs, PeopleHands touches, Props props, Func<nint, int, bool> freeHand, Func<int, bool> phoneIn, TumbleMap map, Action save,
    Throwing throwing, Tumbling tumbling, IPropConsent consent, Func<nint, bool> leaning, Func<nint, bool> stoodOff) {
    internal const int Arms = 0, Head = 1;
    internal static readonly string[] Ways = ["In your arms", "On your head"];
    internal const float Far = 14;
    private const float Lob = 1.2f, LobAt = .3f, LetsGo = .46f, SwingOver = .60f, Hops = .42f;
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
        public Vector4 HandsAt;
        public nint Whom; public uint WhomIs; public Vector3 WhomAt, WhomOff;        // (thrown at them: where they stood last, the spot on them off that)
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
    private Vector3 to; private nint toWhom; private string toIdent = string.Empty;
    private double since, aimsSince;
    private static double Now => clock.Elapsed.TotalSeconds;

    internal bool Any => on || held.Count > 0;
    internal bool Holding => on;
    internal bool Aiming => aims;
    internal string? Who() => on ? config.MinionWay == Head ? "on your head" : "in your arms" : null;
    private Vector3 MyTune => new(config.MinionUp, config.MinionOut, config.MinionTurn);

    private Vector4 MyHands => new(config.MinionLeftUp, config.MinionLeftSide, config.MinionRightUp, config.MinionRightSide);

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
        if(way == Arms && !(on && config.MinionWay == Arms) && !Usable(me.Address, 0, null) && !Usable(me.Address, 1, null)) { Say("Your hands are full."); return; }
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
            if(on || held.ContainsKey(me.Address)) Wants(me.Address, on, config.MinionWay, MyTune, MyHands, throws, to, toWhom, since, true);
        }
        foreach(var remote in pairs.All) {
            var m = remote.Minion;
            if(remote.Owner != 0 && (m.On || held.ContainsKey(remote.Owner))) Wants(remote.Owner, m.On, m.Way, m.Tune, m.HandsAt, m.Throw, m.To, m.Throw == ThrowOf(remote.Owner) ? 0 : Whom(remote), m.Since, false);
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

    private int ThrowOf(nint owner) => held.TryGetValue(owner, out var h) ? h.Throw : 0;
    /// <summary>Whom a pair's is thrown at, if that one lets what they throw hit them.</summary>
    private nint Whom(RemotePlayer remote) =>
        remote.Minion.Whom.Length > 0 && pairs.ByIdent.TryGetValue(remote.Minion.Whom, out var who) && who != remote.Owner && ObjectAlive(who) && consent.MayHit(who, from: (remote.Uid, remote.Owner)) ? who : 0;

    private void Wants(nint owner, bool wants, int way, Vector3 tune, Vector4 hands, int thrown, Vector3 where, nint whom, double from, bool mine) {
        if(!held.TryGetValue(owner, out var h)) {
            if(!wants || !Presence.Has(owner) || MinionOf(owner) is not (not 0 and var minion) || Mounted(owner)) return;
            h = new Hold { Owner = owner, Minion = minion, OwnerIs = Presence.Number(owner), MinionIs = Presence.Number(minion), Way = way, Tune = tune, Throw = thrown };
            if(!Measure(h) || !Game(h, out h.At, out h.Turn)) return;
            held[owner] = h;
            // (had already, and only now in sight, or drawn anew: in their arms at once)
            Goes(h, Now - from < .5 ? Phase.Up : Phase.Held);
        }
        (h.Tune, h.HandsAt) = (tune, hands);
        h.Wanted = wants;
        if(thrown != h.Throw) {
            h.Throw = thrown;
            if(h.Now is Phase.Up or Phase.Held && Root(owner, out var at, out _, out _) && Vector3.Distance(at, where) < Far * 1.6f) { h.To = where; h.Way = way; AimsAt(h, whom); Goes(h, Phase.Swing); return; }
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

    private static void AimsAt(Hold h, nint whom) {
        h.Whom = 0;
        if(whom == 0 || !Presence.Has(whom) || !Root(whom, out var at, out _, out _)) return;
        (h.Whom, h.WhomIs, h.WhomAt, h.WhomOff) = (whom, Presence.Number(whom), at, h.To - at);
        // (not where they are here: the chest, then)
        if(h.WhomOff.Length() > 3) h.WhomOff = Vector3.UnitY * 1.1f;
    }
    /// <summary>They may be walking: after them, by as much. False: it's at nobody, or they've gone.</summary>
    private static bool Follows(Hold h, out Vector3 by) {
        by = default;
        if(h.Whom == 0) return false;
        if(!Presence.Has(h.Whom) || Presence.Number(h.Whom) != h.WhomIs || !ObjectAlive(h.Whom) || !Root(h.Whom, out var at, out _, out _) || (by = at - h.WhomAt).Length() > 2) { h.Whom = 0; by = default; return false; }
        h.WhomAt = at;
        h.To = at + h.WhomOff;
        return true;
    }

    private static void Goes(Hold h, Phase to) => (h.Now, h.T, h.From, h.FromTurn) = (to, 0, h.At, h.Turn);

    private void Step(Hold h, float dt) {
        h.T += dt;
        h.Anim = HeldLoop.Sits(h.Minion, h.Anim, LedAnimation.Idle);   // (it'd run on the spot as you walk)
        if(h.Now == Phase.Swing) Follows(h, out _);
        switch(h.Now) {
            case Phase.Up when h.T >= .5f: Goes(h, Phase.Held); break;
            case Phase.Swing when h.T >= LetsGo:
                h.Middle = h.At + Vector3.Transform(Vector3.UnitY, h.Turn) * (h.High / 2);
                h.Speed = h.Whom != 0 ? RpThrowSpeed(h.Middle, h.To, LobAt) : RpThrowSpeed(h.Middle, h.To + Vector3.UnitY * Round(h), Lob);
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
        Tumble.Leg[]? parts = null;
        if(Follows(h, out var by)) { h.Middle += by; parts = PartsOf(h.Whom, Round(h)); }
        for(var left = dt; left > 1e-5f;) {
            var step = MathF.Min(left, 1 / 60f); left -= step;
            Vector3 was = h.Middle, fast = h.Speed;
            var stops = Flies(ref h.Middle, ref h.Speed, Round(h), step);
            if(parts != null && OnThem(parts, was, stops is { } wall ? wall.At + wall.Normal * Round(h) : h.Middle) is { } skin) { Strikes(h, skin.At, skin.Normal, fast); parts = null; continue; }
            if(stops is not { } hit) continue;
            // (off something else first: it's at nobody any more)
            (h.Whom, parts) = (0, null);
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

    private static Tumble.Leg[]? PartsOf(nint who, float round) {
        if(RpBodyParts(who, default) is not { } parts) return null;
        for(var i = 0; i < parts.Length; i++) parts[i] = new Tumble.Leg(parts[i].A, parts[i].B, parts[i].R + round * .7f, default);
        return parts;
    }
    private static (Vector3 At, Vector3 Normal)? OnThem(Tumble.Leg[] parts, Vector3 from, Vector3 to) =>
        Vector3.Distance(from, to) is > 1e-5f and var far && Throwing.RpOnParts(parts, from, (to - from) / far, far) is { } hit ? (hit.At, hit.Normal) : null;

    /// <summary>It's hit them: off them it goes, and they're knocked back.</summary>
    private void Strikes(Hold h, Vector3 at, Vector3 normal, Vector3 fast) {
        var into = MathF.Min(Vector3.Dot(fast, normal), 0);
        h.Middle = at + normal * .02f;
        h.Speed = (fast - normal * into) * .3f - normal * (into * .35f) + Vector3.UnitY * .6f;
        h.SpinOn *= .6f;
        tumbling.RpStruck(h.Whom, new TumbleRun.Met(0, fast, -into), Math.Clamp(h.High * 1.2f, .2f, 1.5f));
        h.Whom = 0;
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
    private readonly record struct Chest(Vector3 At, Vector3 Ahead, Vector3 Left, float Arm, Vector3 LeftShoulder, Vector3 RightShoulder) {
        /// <summary>That spot for a palm, or as near to it as that arm gets: moved from there, it's the hand that moves.</summary>
        public Vector3 Reach(int side, Vector3 spot, Vector3 fingers) {
            var shoulder = side == 0 ? LeftShoulder : RightShoulder;
            var palm = fingers * (.13f * Arm);
            var off = spot - palm - shoulder; var far = off.Length();
            return far > .95f * Arm ? shoulder + off * (.95f * Arm / far) + palm : spot;
        }
    }

    private static unsafe bool ChestOf(nint who, out Chest chest) {
        chest = default;
        var pose = Pose(who, out _);
        if(pose == null || !Root(who, out var at, out var turn, out var scale)) return false;
        var body = BodyFor(who);
        if(!Read(pose, BoneIndex(body, pose, "j_sako_l"), out var l, out _) || !Read(pose, BoneIndex(body, pose, "j_sako_r"), out var r, out _) ||
           !Read(pose, BoneIndex(body, pose, "j_ude_a_l"), out var upper, out _) || !Read(pose, BoneIndex(body, pose, "j_ude_a_r"), out var other, out _) || !Read(pose, BoneIndex(body, pose, "j_ude_b_l"), out var elbow, out _) || !Read(pose, BoneIndex(body, pose, "j_te_l"), out var wrist, out _)) return false;
        var left = SafeNormal(Horizontal(Vector3.Transform(l - r, turn)), Vector3.Transform(Vector3.UnitX, turn));
        var arm = (Vector3.Distance(upper, elbow) + Vector3.Distance(elbow, wrist)) * scale.Y;
        chest = new(at + Vector3.Transform((l + r) / 2 * scale, turn), Vector3.Cross(left, Vector3.UnitY), left, arm, at + Vector3.Transform(upper * scale, turn), at + Vector3.Transform(other * scale, turn));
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
                var moved = Vector3.UnitY * (side == 0 ? h.HandsAt.X : h.HandsAt.Z) + out_ * (side == 0 ? h.HandsAt.Y : h.HandsAt.W);
                if(swings) hand.Hold(at + Vector3.UnitY * (h.High * .4f) + out_ * wide, out_, SafeNormal(c.Ahead + Vector3.UnitY * .5f, c.Ahead), Beside);
                // (the left one under it, the other one round it. Only one free: that's under it)
                else if(side == 0 || !l) Put(at + out_ * (wide * .25f), SafeNormal(-Vector3.UnitY + c.Ahead * .15f, -Vector3.UnitY), SafeNormal(-out_ + c.Ahead * .35f, -out_), Under);
                else Put(at + Vector3.UnitY * MathF.Min(h.High * .45f, .5f * c.Arm) + out_ * wide + c.Ahead * (h.Deep * .2f), SafeNormal(out_ + c.Ahead * .35f, out_), SafeNormal(c.Ahead - out_ * .35f + Vector3.UnitY * .25f, c.Ahead), Beside);
                void Put(Vector3 spot, Vector3 facing, Vector3 fingers, float[] bends) => hand.Hold(c.Reach(side, spot, fingers) + moved, facing, fingers, bends);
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
        // (somebody under the mouse, nearer than what's behind them: at them, just there)
        var whom = throwing.PersonUnder(me.Address, camera, way, Vector3.Distance(camera, there));
        if(whom.Hit != 0) there = whom.At;
        var flat = Horizontal(there - at); var far = flat.Length();
        // (further than that: as far as it goes, that way)
        if(far > Far) { whom = default; var end = at + flat / far * Far; there = map.Hits(end with { Y = MathF.Max(at.Y, there.Y) + 2.5f }, -Vector3.UnitY, 30)?.At ?? end with { Y = at.Y }; }
        var (lands, up, hit) = Lands(h, c, there, whom.Hit);
        var why = far < .8f ? "Too close." : Vector3.Dot(SafeNormal(flat, c.Ahead), c.Ahead) < -.2f ? "That's behind you." : hit ? null : "Nothing there to land on.";
        Throwing.RpLandMark(ImGui.GetForegroundDrawList(), lands, up, why == null, false, h.Wide + .08f);
        PluginTip.Show(whom.Hit != 0 ? $"Throw your minion at {throwing.NameOf(whom.Hit)}" : "Throw your minion", why, ("Throw", "LMB"), ("Never mind", "RMB"));
        if(why != null || Now - aimsSince < .15 || h.Now != Phase.Held || !ImGui.IsMouseClicked(ImGuiMouseButton.Left)) return;
        ThrowTo(there, whom.Hit);
    }

    internal void ThrowTo(Vector3 there, nint whom) =>
        (to, toWhom, toIdent, throws, on, aims) = (there, whom, whom != 0 && pairs.IdentOf(whom) is { Length: > 0 } ident ? ident : string.Empty, throws % (1 << 24) + 1, false, false);

    /// <summary>Just as it'll fly: what it comes down on first.</summary>
    private (Vector3 At, Vector3 Normal, bool Hit) Lands(Hold h, in Chest c, Vector3 there, nint whom) {
        var middle = c.At + SafeNormal(Horizontal(there - c.At), c.Ahead) * (.85f * c.Arm + h.Deep * .5f) + Vector3.UnitY * ((h.Way == Head ? .35f : .05f) * c.Arm);
        var parts = whom != 0 ? PartsOf(whom, Round(h)) : null;
        var speed = parts != null ? RpThrowSpeed(middle, there, LobAt) : RpThrowSpeed(middle, there + Vector3.UnitY * Round(h), Lob);
        for(var i = 0; i < 90; i++) {
            var was = middle;
            var stops = Flies(ref middle, ref speed, Round(h), 1 / 30f);
            if(parts != null && OnThem(parts, was, stops is { } wall ? wall.At + wall.Normal * Round(h) : middle) is { } skin) return (skin.At, skin.Normal, true);
            if(stops is { } hit) return (hit.At, hit.Normal, true);
        }
        return (there, Vector3.UnitY, false);
    }

    // ---------------------------------------------------------------- what pairs are told, and tell

    private double thrownAt = -100; private int said;
    /// <summary>"mnh": held or not, how, moved by how much, which throw it is and where to. "mnt": the hands on it, moved.
    /// "mnw": whom it's thrown at. An original knows none of them, and leaves them.</summary>
    internal string State() {
        if(throws != said) { (said, thrownAt) = (throws, shown ? Now : -100); shown = true; }
        var flies = Now - thrownAt < 4;
        if(!on && !flies) return string.Empty;
        var t = MyTune;
        var more = new StringBuilder();
        if(MyHands is var at && at != default) more.Append(System.Globalization.CultureInfo.InvariantCulture, $",\"mnt\":[{at.X:0.###},{at.Y:0.###},{at.Z:0.###},{at.W:0.###}]");
        if(flies && toIdent.Length > 0) more.Append(",\"mnw\":\"").Append(toIdent).Append('"');
        ForOriginals(more);
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $",\"mnh\":[{(on ? 1 : 0)},{config.MinionWay},{t.X:0.###},{t.Y:0.###},{t.Z:0.###},{throws}{(flies ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $",{to.X:0.##},{to.Y:0.##},{to.Z:0.##}") : string.Empty)}]") + more;
    }

    // (an original has nothing that moves a minion. But it shows hands that rest on something, "hso": told as that, theirs hold it on those screens too, and
    // swing. "mnf": that they're these, so nobody who knows "mnh" takes them for hands on a wall. "hss": no step up to it)
    private readonly (Vector3 At, Vector3 Out, Vector3 Fingers)?[] told = new (Vector3, Vector3, Vector3)?[2];
    private void ForOriginals(StringBuilder text) {
        if(SelfActor() is not { } me || !held.TryGetValue(me.Address, out var h) || leaning(me.Address) || !Root(me.Address, out var root, out var faces, out _)) { told[0] = told[1] = null; return; }
        // (kept as it's turned from them, and only told anew once it's moved a bit: not with every breath)
        var yaw = MathF.Round(Yaw(faces) * 60) / 60;
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
        var back = Quaternion.Conjugate(turn);
        var any = false;
        for(var side = 0; side < 2; side++) {
            if(h.Hands[side] is not { Going: false } hand || hand.At == default) { told[side] = null; continue; }
            (Vector3 At, Vector3 Out, Vector3 Fingers) now = (Vector3.Transform(hand.At - root, back), Vector3.Transform(hand.Out, back), Vector3.Transform(hand.Fingers, back));
            if(told[side] is not { } was || Vector3.Distance(was.At, now.At) > .025f || Vector3.Dot(was.Out, now.Out) < .97f || Vector3.Dot(was.Fingers, now.Fingers) < .97f) told[side] = now;
            var (at, out_, fingers) = told[side]!.Value;
            (at, out_, fingers) = (Vector3.Transform(at, turn), Vector3.Transform(out_, turn), Vector3.Transform(fingers, turn));
            if(!float.IsFinite(at.LengthSquared() + out_.LengthSquared() + fingers.LengthSquared()) || at.Length() > 3.9f) { told[side] = null; continue; }
            text.Append(System.Globalization.CultureInfo.InvariantCulture, $"{(any ? "," : ",\"hso\":[")}[{side},{at.X:0.##},{at.Y:0.##},{at.Z:0.##},{out_.X:0.##},{out_.Y:0.##},{out_.Z:0.##},{fingers.X:0.##},{fingers.Y:0.##},{fingers.Z:0.##}");
            foreach(var bend in hand.FingerBends) text.Append(System.Globalization.CultureInfo.InvariantCulture, $",{bend:0}");
            text.Append(",0.05,0]");
            any = true;
        }
        if(!any) return;
        var own = stoodOff(me.Address);
        text.Append(own ? "],\"mnf\":1" : "],\"hss\":[0,0,0,0],\"mnf\":2");
    }

    internal static void Receive(RemotePlayer remote, JsonElement d) {
        var side = remote.Minion;
        if(d.Says("mnf", out var only) && only.NumInt32(out var which)) { remote.Standing.Leans = null; if(which == 2) remote.Standing.Stance = null; }
        side.Whom = d.Says("mnw", out var whom) && whom.ValueKind == JsonValueKind.String && whom.GetString() is { Length: > 0 and <= 96 } ident ? ident : string.Empty;
        side.HandsAt = default;
        if(d.Says("mnt", out var hands) && hands.ValueKind == JsonValueKind.Array && hands.GetArrayLength() == 4 && hands[0].NumSingle(out var lu) && hands[1].NumSingle(out var ls) && hands[2].NumSingle(out var ru) && hands[3].NumSingle(out var rs) && float.IsFinite(lu + ls + ru + rs))
            side.HandsAt = Vector4.Clamp(new(lu, ls, ru, rs), new(-HandMost), new(HandMost));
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
    internal const float Most = .4f, HandMost = .2f;
}
