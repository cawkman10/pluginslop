using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Ape.Posing;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using CharacterStruct = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using GameObjectStruct = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace GrabbySlappy;

/// <summary>Where a pair who leads you wants you, and how they go.</summary>
internal sealed class LeadInfo {
    public Vector3 Spot;
    public Vector2 Velocity;
    public bool Jumping, FaceToFace, Calling, Turning, Moving;
    public float Facing = float.NaN;
    public Vector3 Leader = new(float.NaN);   // (where they are, as they see it)
    public DateTime At;
}

/// <summary>A pair's side of walking together.</summary>
internal sealed class WalkSide {
    public LeadInfo? Lead;
    public int ClaimCount = -1;
    public DateTime ClaimAt, JoinedAt;
    public string Follows = string.Empty;    // (whom they walk after themselves)
}

/// <summary>Walking hand in hand, and carrying: whom you lead come along beside you - a little behind as you set off, pulled by the hand. On your screen they're
/// drawn at their place there; they're told it, and their own game walks them to it (Following.cs). Who leads: the one who carries; hand in hand whoever
/// pressed a movement key last, and before anybody has, the one whose hand took the other's.</summary>
internal sealed class Leading(Settings config, Pairs pairs, HeldHands held, Carrying carrying) {
    private sealed class One {
        public required RemotePlayer Remote;
        public Vector3 At, LastReal, RealDelta;
        public float Side = 1, Apart, Facing, RealStep, WalkingFor, StoppedFor, Trail, Drag, TrailSpeed, FootY = float.NaN, GroundY;
        public Vector2 GroundFrom = new(float.NaN);
        public bool Trailing, Face, Going, Wanted;
        public int Slot = -1;
        public readonly DrawOffset Offset = new();
    }

    private readonly Dictionary<nint, One> led = ByAddress.Map<One>();
    private int claimCount;
    private DateTime claimAt;
    private Vector3 lastAt, velocity, step, groundFrom = new(float.NaN);
    private bool hadAt, jumping, moving, turning;
    private float lastYaw;
    private double turnedAt;
    private float ground, aboveGround;
    /// <summary>Whom you walk after: 0, nobody (Following.cs).</summary>
    internal Func<nint> Follows { private get; set; } = static () => 0;

    internal bool Any => led.Count > 0;

    /// <summary>A movement key of yours, pressed: you lead from here on.</summary>
    internal void ClaimLead() {
        if(held.With.Count == 0) return;
        claimCount++;
        claimAt = DateTime.UtcNow;
    }

    internal bool ILead(RemotePlayer remote) {
        if(carrying.ICarry(remote)) return true;
        if(carrying.CarriesMe(remote)) return false;
        // (a chain: whoever walks after somebody else leads the rest of the line)
        bool theyFollow = remote.Walk.Follows.Length > 0 && remote.Walk.Follows != Presence.MyIdent(), iFollow = Follows() is var after and not 0 && after != remote.Owner;
        if(iFollow != theyFollow) return iFollow;
        if(claimAt == default && remote.Walk.ClaimAt == default) { foreach(var w in held.With) if(w.Remote == remote) return w.Holds; return false; }
        return claimAt >= remote.Walk.ClaimAt;
    }

    // ---------------------------------------------------------------- every frame

    internal void Update(float dt) {
        if(led.Count == 0 && held.With.Count == 0 && !carrying.CarryingNow) { hadAt = false; return; }
        dt = Math.Clamp(dt, .001f, .1f);
        if(!config.Enabled || Client.IsGPosing || BetweenAreas || SelfActor() is not { } self || !Root(self.Address, out _, out _, out _)) { foreach(var l in led.Values) l.Going = true; hadAt = false; Step(dt); return; }
        Mine(self, dt);
        foreach(var l in led.Values) l.Wanted = false;
        foreach(var w in held.With) if(ILead(w.Remote)) ByHand(self, w, dt);
        foreach(var c in carrying.Ones) if(c.On && pairs.For(c.Target) is { } remote) Carried(self, remote, c.Slot, dt);
        foreach(var l in led.Values) if(!l.Wanted) l.Going = true;
        Step(dt);
    }

    private unsafe void Mine(Dalamud.Game.ClientState.Objects.Types.IGameObject self, float dt) {
        var at = self.Position;
        var moved = hadAt ? Horizontal(at - lastAt) : default;
        step = moved.Length() < .6f ? moved : default;
        if(!hadAt) lastYaw = self.Rotation;
        (lastAt, hadAt) = (at, true);
        moving = moved.Length() / dt > .4f;
        // (on the spot: whoever's with you turns as much)
        var now = clock.Elapsed.TotalSeconds;
        if(MathF.Abs(WrapPi(self.Rotation - lastYaw)) / dt > .6f) turnedAt = now;
        (lastYaw, turning) = (self.Rotation, !moving && now - turnedAt < .2);
        velocity = Vector3.Lerp(velocity, step / dt, 1 - MathF.Exp(-dt * 10));
        jumping = ((CharacterStruct*)self.Address)->IsJumping();
        if(!(Vector3.DistanceSquared(at, groundFrom) < .05f * .05f)) {
            ground = FloorRay.Under(at, at.Y) is { } mine && mine <= at.Y + .3f && mine > at.Y - 3 ? MathF.Min(mine, at.Y) : at.Y;
            groundFrom = at;
        }
        aboveGround = Math.Clamp(at.Y - ground, 0, 4);
    }

    private unsafe One? Start(RemotePlayer remote, Vector3 me, float yaw) {
        if(led.TryGetValue(remote.Owner, out var l)) { l.Going = false; l.Wanted = true; l.Remote = remote; return l; }
        var obj = ObjectAt(remote.Owner);
        if(obj == null) return null;
        var real = (Vector3)obj->Position;
        var from = real + (TakeOver?.Invoke(remote.Owner) ?? default);
        return led[remote.Owner] = new One { Remote = remote, At = from, LastReal = real, Facing = obj->Rotation, Apart = Math.Clamp(Horizontal(from - me).Length(), .45f, .95f), Wanted = true,
            Side = Vector3.Dot(Horizontal(real - me), Vector3.Transform(Vector3.UnitX, Yaw(yaw))) >= 0 ? 1 : -1 };
    }

    private static Quaternion Yaw(float yaw) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);

    private void ByHand(Dalamud.Game.ClientState.Objects.Types.IGameObject self, in HeldHands.Partner w, float dt) {
        var (me, yaw) = (self.Position, self.Rotation);
        if(led.TryGetValue(w.Who, out var had) && had.Wanted) return;
        var (whom, both) = (w.Who, 0);
        foreach(var one in held.With) if(one.Who == whom) both++;
        var (natural, closer) = (.7f, float.MaxValue);
        if(HeldHands.Arm(self.Address, w.Mine) is { } mine && HeldHands.Arm(w.Who, w.Theirs) is { } theirs) {
            natural = Math.Clamp(BodyReach.ApartFor(mine, theirs), .4f, .95f);
            if(BodyReach.ApartAtMost(mine, theirs) is { } most) closer = MathF.Max(most, .3f);
        }
        // (it begins when you move off: standing they stay where they are, unless they're to come closer)
        if(had == null && !moving) { if(both < 2) TurnedRound(w, me, yaw, null); return; }
        if(Start(w.Remote, me, yaw) is not { } l) return;
        (l.Slot, l.Face) = (-1, both > 1);                       // (both hands: face to face)
        if(!l.Face) TurnedRound(w, me, yaw, l);
        l.Side = w.Mine == 0 ? 1 : -1;
        Beside(l, me, yaw, MathF.Min(natural, closer), dt);
        l.At.Y = Feet(l, dt);
        l.Facing = TurnToward(l.Facing, l.Face ? yaw + MathF.PI : yaw, 6 * dt);
    }

    /// <summary>You turned round quickly: they're on your other side now, so the hands change over.</summary>
    private void TurnedRound(in HeldHands.Partner w, Vector3 me, float yaw, One? l) {
        if(!w.Holds || !Root(w.Who, out var there, out var theirTurn, out _)) return;
        var way = Horizontal((l?.At ?? there) - me);
        var lateral = Vector3.Dot(way, Vector3.Transform(Vector3.UnitX, Yaw(yaw)));
        if(way.LengthSquared() < .01f || MathF.Abs(lateral) < .12f) return;
        var mine = lateral > 0 ? 0 : 1;
        var theirs = 1 - mine;
        // (walking, they face your way: that hand. Standing: whichever of theirs is toward you)
        if(l == null) { var side = Vector3.Dot(-way, Vector3.Transform(Vector3.UnitX, theirTurn)); theirs = MathF.Abs(side) < .12f ? w.Theirs : side > 0 ? 0 : 1; }
        if(mine != w.Mine || theirs != w.Theirs) held.TurnedRound(w.Who, mine, theirs);
    }

    private const float Trail = .05f, Drag = .08f, Setting = .4f;   // (as the original has them, so both screens show the same)

    private void Beside(One l, Vector3 me, float yaw, float apart, float dt) {
        l.Apart += (apart - l.Apart) * (1 - MathF.Exp(-dt * 3));
        var to = Horizontal(l.At - me);
        var far = to.Length();
        // (setting off they're caught out, and fall behind; then they keep up, and come level as you stop)
        var on = moving && !l.Face;
        if(on) { l.WalkingFor += dt; l.StoppedFor = 0; } else { l.WalkingFor = 0; l.StoppedFor += dt; }
        var settle = SmoothStep(Math.Clamp((l.WalkingFor - .4f) / .6f, 0, 1));
        float Ease(float now, float cruise) {
            var wanted = on ? cruise + (Setting - cruise) * (1 - settle) : MathF.Min(.05f, cruise);
            return now + (wanted - now) * (1 - MathF.Exp(-dt * (wanted > now ? 8 : on ? 1.2f : 1.5f)));
        }
        (l.Trail, l.Drag) = (Ease(l.Trail, Trail), Ease(l.Drag, Drag));
        var going = velocity.Length();
        l.TrailSpeed += (going - l.TrailSpeed) * (1 - MathF.Exp(-dt * (going > l.TrailSpeed ? 8 : 1.2f)));
        var back = l.Face ? 0 : l.Trail * Math.Clamp(l.TrailSpeed * .12f + MathF.Min(l.TrailSpeed, 1) * .3f, 0, .8f);
        var behind = back + l.Drag * .25f;
        var keep = MathF.Sqrt(l.Apart * l.Apart + behind * behind) + .08f;
        if(far > keep) l.At = new Vector3(me.X, l.At.Y, me.Z) + to / far * keep;
        if(l.Face) { Front(l, me, yaw, MathF.Min(l.Apart, .75f), dt); return; }
        // (standing, they stay where they are: turning on the spot doesn't swing them round)
        if(on || l.StoppedFor < 2 && l.Trailing) {
            var turn = Yaw(yaw);
            var beside = me + Vector3.Transform(new Vector3(l.Side * l.Apart, 0, -back), turn);
            if(on) l.At += step * (1 - l.Drag * .35f);
            l.At += Horizontal(beside - l.At) * (1 - MathF.Exp(-dt * (on ? 6 * (1 - l.Drag * .5f) : 2.5f)));
        }
        if(on) l.Trailing = true; else if(l.StoppedFor >= 2) l.Trailing = false;
    }

    private void Front(One l, Vector3 me, float yaw, float apart, float dt) {
        var there = me + Vector3.Transform(Vector3.UnitZ, Yaw(yaw)) * apart;
        if(moving) l.At += step;
        l.At += Horizontal(there - l.At) * (1 - MathF.Exp(-dt * (moving ? 6 : 4)));
    }

    /// <summary>(Carried) what's seen of them hangs on you. Their own character keeps near you, where they'll stand once they're put down.</summary>
    private void Carried(Dalamud.Game.ClientState.Objects.Types.IGameObject self, RemotePlayer remote, int slot, float dt) {
        if(Start(remote, self.Position, self.Rotation) is not { } l) return;
        (l.Slot, l.Face) = (slot, false);
        Front(l, self.Position, self.Rotation + Carrying.Angle(slot), .75f, dt);
        l.At.Y = Feet(l, dt);
        l.Facing = TurnToward(l.Facing, self.Rotation, 6 * dt);
    }

    /// <summary>On their own ground, eased up and down steps - and as far off it as you are, in a jump.</summary>
    private float Feet(One l, float dt) {
        var spot = new Vector2(l.At.X, l.At.Z);
        if(!(Vector2.DistanceSquared(spot, l.GroundFrom) < .03f * .03f)) {
            var had = !float.IsNaN(l.GroundFrom.X);
            l.GroundY = FloorRay.Under(l.At, had ? MathF.Max(l.GroundY, ground) : ground) is { } y && MathF.Abs(y - ground) < 3 ? y : ground;
            l.GroundFrom = spot;
        }
        if(float.IsNaN(l.FootY) || MathF.Abs(l.FootY - l.GroundY) > 3) l.FootY = l.GroundY;
        l.FootY += (l.GroundY - l.FootY) * (1 - MathF.Exp(-dt * 14));
        return l.FootY + aboveGround;
    }

    /// <summary>Each drawn at their place - or on their way back to where they stand.</summary>
    private unsafe void Step(float dt) {
        foreach(var (who, l) in led) {
            var obj = ObjectAt(who);
            if(obj == null) { led.Remove(who); continue; }
            var real = (Vector3)obj->Position;
            l.RealDelta = Horizontal(real - l.LastReal);
            if(l.RealDelta.Length() > .6f) l.RealDelta = default;
            l.RealStep = l.RealDelta.Length();
            l.LastReal = real;
            if(Vector3.DistanceSquared(l.At, real) > 60 * 60) l.Going = true;
            if(l.Going) {
                l.At = Vector3.Lerp(l.At, real, 1 - MathF.Exp(-dt * 5));
                if(Vector3.Distance(l.At, real) is < .05f or > 60) { obj->SetDrawOffset(0, 0, 0); led.Remove(who); continue; }
            } else obj->SetRotation(l.Facing);
            if(Root(who, out var drawn, out _, out _)) l.Offset.Learn(Horizontal(drawn - real), l.RealStep);
            // (seen in the next frame: where both will be by then)
            l.Offset.Write(obj, l.At + (l.Going ? default : step) - (real + l.RealDelta), obj->Rotation);
        }
    }

    /// <summary>How far off where they stand somebody's drawn by Following.cs, as they come to be led.</summary>
    internal Func<nint, Vector3>? TakeOver { private get; set; }
    /// <summary>(They lead now) how far off they're drawn: let go of here.</summary>
    internal Vector3 GiveUp(nint who) => led.Remove(who, out var l) ? l.At - l.LastReal : default;

    /// <summary>(Turned off) everybody where they stand, at once.</summary>
    internal unsafe void Clear() {
        foreach(var who in led.Keys) { var obj = ObjectAt(who); if(obj != null) obj->SetDrawOffset(0, 0, 0); }
        led.Clear();
        hadAt = false;
    }

    // ---------------------------------------------------------------- what pairs are told, and tell

    internal unsafe void State(StringBuilder text) {
        text.Append(",\"lc\":").Append(claimCount);
        if(Follows() is var after and not 0 && pairs.IdentOf(after) is { Length: > 0 } whom) {
            text.Append(",\"fwt\":\"").Append(whom).Append('"');
            if(SelfActor() is { } own) text.Append(",\"me\":[").Append(Tenth(own.Position.X)).Append(',').Append(Tenth(own.Position.Y)).Append(',').Append(Tenth(own.Position.Z)).Append(']');
        }
        if(led.Count == 0 && held.With.Count == 0 || SelfActor() is not { } self) return;
        var many = 0;
        foreach(var l in led.Values) if(!l.Going) Tell(l.Remote, l.At, l.Face, true);
        // (not walked off yet: where they stand, so they turn with you on the spot)
        foreach(var w in held.With) if(w.Holds && !led.ContainsKey(w.Who) && ObjectAt(w.Who) is var obj && obj != null) Tell(w.Remote, obj->Position, false, false);
        if(many > 0) text.Append(']');

        void Tell(RemotePlayer remote, Vector3 spot, bool face, bool walks) {
            if(pairs.IdentOf(remote.Owner) is not { Length: > 0 } to) return;
            var at = self.Position;
            text.Append(many++ == 0 ? ",\"l\":[" : ",").Append("{\"to\":\"").Append(to).Append("\",\"p\":[").Append(Cm(spot.X)).Append(',').Append(Cm(spot.Y)).Append(',').Append(Cm(spot.Z))
                .Append("],\"v\":[").Append(Cm(velocity.X)).Append(',').Append(Cm(velocity.Z)).Append("],\"w\":").Append(Control.Instance() is var control && control != null && control->IsWalking ? 1 : 0).Append(",\"j\":").Append(jumping ? 1 : 0)
                .Append(",\"r\":").Append(Cm(self.Rotation)).Append(",\"f\":").Append(face ? 1 : 0).Append(",\"t\":").Append(turning ? 1 : 0).Append(",\"mv\":").Append(velocity.LengthSquared() > .09f ? 1 : 0).Append(",\"ld\":").Append(walks ? 1 : 0)
                .Append(",\"a\":0,\"dr\":").Append(Cm(self.Rotation)).Append(",\"m\":[").Append(Cm(at.X)).Append(',').Append(Cm(at.Y)).Append(',').Append(Cm(at.Z)).Append("]}");
        }
    }
    private static string Cm(float v) => F(MathF.Round(v, 2));
    private static string Tenth(float v) => F(MathF.Round(v, 1));

    internal static void Receive(RemotePlayer remote, JsonElement d) {
        var walk = remote.Walk;
        var claims = Int(d, "lc", -1);
        if(walk.ClaimCount >= 0 && claims > walk.ClaimCount) walk.ClaimAt = DateTime.UtcNow;
        walk.ClaimCount = claims;
        walk.Follows = Str(d, "fwt") is { Length: <= 96 } follows ? follows : string.Empty;
        var mine = Presence.MyIdent();
        LeadInfo? forMe = null;
        if(mine.Length > 0 && d.Says("l", out var list) && list.ValueKind == JsonValueKind.Array)
            foreach(var e in list.EnumerateArray()) {
                if(e.ValueKind != JsonValueKind.Object || Str(e, "to") != mine || !e.TryGetProperty("p", out var p) || Vec(p, 0, 3) is not { } spot || spot.Length() > 100000) continue;
                float Turn(string word) => e.TryGetProperty(word, out var v) && v.NumSingle(out var turn) && float.IsFinite(turn) && MathF.Abs(turn) <= 7 ? turn : float.NaN;
                forMe = new LeadInfo { Spot = spot, Jumping = Int(e, "j", 0) == 1, Facing = Turn("r"), FaceToFace = Int(e, "f", 0) == 1, Turning = Int(e, "t", 0) == 1, Moving = Int(e, "mv", 1) == 1, Calling = Int(e, "c", 0) == 1, At = DateTime.UtcNow };
                if(e.TryGetProperty("m", out var m) && Vec(m, 0, 3) is { } at && Vector3.Distance(at, spot) < 4) forMe.Leader = at;
                if(e.TryGetProperty("v", out var go) && go.ValueKind == JsonValueKind.Array && go.GetArrayLength() == 2 && Finite(go[0]) is { } vx && Finite(go[1]) is { } vz)
                    forMe.Velocity = Vector2.Clamp(new(vx, vz), new(-15), new(15));
                break;
            }
        walk.Lead = forMe;
    }
}
