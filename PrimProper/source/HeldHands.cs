using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Ape.Posing;

namespace GrabbySlappy;

/// <summary>Hand in hand with a pair: asked for, agreed by both, and the two hands brought together wherever you both are. Yours on theirs, theirs on yours,
/// and two of your pairs with each other. The one who asked holds, and only they say it ("h", a hand on a hand, as the original has it). Who leads whom:
/// Leading.cs.</summary>
internal sealed class HeldHands(Settings config, Pairs pairs, Consents consents, PeopleHands touches, Leans leans, Func<nint, int, bool> freeHand, Func<nint, bool> carried) {
    /// <summary>One whose hand you hold, or have asked for.</summary>
    internal sealed class Ask {
        public nint Target;
        public string To = string.Empty, Name = string.Empty;
        public int Mine, Theirs;             // (which hand of yours, which of theirs)
        public bool On, WasOn;
        public double AskedAt, FarSince = -1, GoneSince = -1, NoSince = -1;
    }
    /// <summary>Two hands in each other.</summary>
    private sealed class Joint {
        public nint A, B;
        public int ASide, BSide;
        public uint AIs, BIs;
        public readonly LeanHand HandA = new(), HandB = new();
        public bool Apart, Both, Seen;
        public bool? First;                  // (A's is the hand behind)
        public float Length;                 // (both arms, as last measured)
    }
    /// <summary>Somebody you're hand in hand with. Holds: it's your hand that took theirs.</summary>
    internal readonly record struct Partner(nint Who, RemotePlayer Remote, int Mine, int Theirs, bool Holds);

    private const double Grace = 6;
    private const float TooFar = 20f, AskWithin = 6f, Reach = .96f;
    private readonly List<Ask> asks = new(2);
    private readonly List<Joint> joints = new();
    private readonly List<Partner> with = new(2);

    internal IReadOnlyList<Ask> Asks => asks;
    /// <summary>Whom you're hand in hand with, agreed: two at most.</summary>
    internal List<Partner> With => with;
    internal bool Waiting { get { foreach(var a in asks) if(!a.On) return true; return false; } }
    /// <summary>Whom, in a word or two.</summary>
    internal string? Who() => with.Count > 0 ? "with " + pairs.NameOf(with[0].Who) + (with.Count > 1 ? " and " + pairs.NameOf(with[1].Who) : string.Empty) : asks.Count > 0 ? "asked " + asks[0].Name : null;
    internal bool Any => asks.Count > 0 || joints.Count > 0;

    private static void Say(string what) => Chat.Print("[Prim & Proper] " + what);
    private bool AskedOf(RemotePlayer remote) { foreach(var a in asks) if(a.Target == remote.Owner) return true; return false; }
    private static bool OnMe(RemotePlayer remote, string mine) => remote.Hand.Holds[0]?.To == mine || remote.Hand.Holds[1]?.To == mine;
    /// <summary>Both said yes. Whoever asks says it by asking.</summary>
    internal bool Agreed(RemotePlayer remote, string mine) => (consents.IAcceptHands(remote.Uid) || AskedOf(remote)) && (remote.Hand.AcceptsMe || remote.Hand.AsksMe || OnMe(remote, mine));

    // ---------------------------------------------------------------- asked for, and let go of

    /// <summary>Your target's hand taken (asked first), or let go of if you have it already. Without a target: everybody's.</summary>
    internal void Toggle() {
        if(SelfActor() is not { } self) return;
        if(Targets.Target is not { } target || target.Address == self.Address) {
            if(asks.Count > 0 || with.Count > 0) LetGo(); else Say("Target someone to hold hands with first.");
            return;
        }
        var who = target.Address;
        if(asks.Find(a => a.Target == who) is { } had) { asks.Remove(had); Say($"You let go of {had.Name}'s hand."); return; }
        if(with.Exists(w => w.Who == who)) { LetGoOf(who); return; }
        Take(who);
    }

    internal void Take(nint who) {
        if(SelfActor() is not { } self) return;
        if(Why(self.Address, who) is { } why) { Say(why); return; }
        var (mine, theirs) = Sides(self.Address, who);
        if(!Free(self.Address, mine)) { (mine, theirs) = (1 - mine, 1 - theirs); if(!Free(self.Address, mine)) { Say("Both your hands are busy."); return; } }
        var one = new Ask { Target = who, To = pairs.IdentOf(who), Name = pairs.NameOf(who), Mine = mine, Theirs = theirs, AskedAt = Now };
        asks.Add(one);
        if(pairs.For(who) is { } remote && !Agreed(remote, Presence.MyIdent())) Say($"Asked to hold {one.Name}'s hand.");
    }

    private string? Why(nint self, nint who) {
        if(!config.Enabled) return "The plugin is disabled.";
        if(NoFollowHere || Client.IsGPosing) return "Holding hands isn't available in duties, PvP, or GPose.";
        if(PassedOut.Me) return "You're passed out.";
        if(Mounted(self) || Mounted(who)) return "Can't hold hands while mounted.";
        if(pairs.For(who) is not { } remote || pairs.IdentOf(who).Length == 0) return "You can only hold hands with pairs.";
        if(carried(self) || carried(who)) return "Not while one of you is carried.";
        if(remote.Hand.DeniesMe) return $"{pairs.NameOf(who)} said no a moment ago.";
        return Root(self, out var here, out _, out _) && Root(who, out var there, out _, out _) && Vector3.Distance(here, there) > AskWithin ? "Too far away. Step closer." : null;
    }

    private bool Free(nint me, int side) => !asks.Exists(a => a.Mine == side) && !with.Exists(w => w.Mine == side) && freeHand(me, side);

    /// <summary>Your hand that's toward them, and theirs toward you. (X is a character's left.)</summary>
    private static (int Mine, int Theirs) Sides(nint me, nint who) {
        if(!Root(me, out var at, out var turn, out _) || !Root(who, out var there, out var theirTurn, out _)) return (1, 0);
        var way = Horizontal(there - at);
        var lateral = Vector3.Dot(way, Vector3.Transform(Vector3.UnitX, turn));
        var mine = lateral > 0 ? 0 : 1;
        var theirs = Vector3.Dot(-way, Vector3.Transform(Vector3.UnitX, theirTurn));
        return (mine, MathF.Abs(theirs) < .12f ? 1 - mine : theirs > 0 ? 0 : 1);
    }

    /// <summary>Everybody's hand, yours on theirs and theirs on yours.</summary>
    internal void LetGo() {
        asks.Clear();
        var mine = Presence.MyIdent();
        foreach(var remote in pairs.All) if(remote.Hand.AsksMe || OnMe(remote, mine)) consents.EndHands(remote.Uid);
    }
    internal void LetGoOf(nint who) {
        if(asks.RemoveAll(a => a.Target == who) == 0 && pairs.For(who) is { } remote) consents.EndHands(remote.Uid);
        Say($"You let go of {pairs.NameOf(who)}'s hand.");
    }
    internal void Clear() {
        foreach(var j in joints) Part(j);
        asks.Clear(); joints.Clear(); with.Clear();
    }

    /// <summary>(You lead, and have turned round) they're on your other side: the hands change over.</summary>
    internal void TurnedRound(nint who, int mine, int theirs) {
        if(asks.Find(a => a.Target == who) is not { } one || one.Mine == mine && one.Theirs == theirs) return;
        if(one.Mine != mine && (asks.Exists(a => a != one && a.Mine == mine) || with.Exists(w => w.Who != who && w.Mine == mine) || !freeHand(SelfActor()?.Address ?? 0, mine))) return;
        (one.Mine, one.Theirs) = (mine, theirs);
    }

    // ---------------------------------------------------------------- the UI, every frame

    private bool Quiet() {
        if(Any || consents.HandsHeardOf) return false;
        foreach(var remote in pairs.All) if(remote.Hand.Any || remote.Hand.AsksMe) return false;
        return true;
    }

    internal void Update() {
        if(Quiet()) { if(with.Count > 0) with.Clear(); return; }
        var mine = Presence.MyIdent();
        if(SelfActor() is not { } self || mine.Length == 0 || !config.Enabled || BetweenAreas) { Clear(); return; }
        with.Clear();
        foreach(var j in joints) j.Seen = false;
        if(!NoFollowHere && !Client.IsGPosing) {
            Mine(self.Address, mine);
            Theirs(self.Address, mine);
        }
        for(var i = joints.Count - 1; i >= 0; i--) if(!joints[i].Seen) { Part(joints[i]); joints.RemoveAt(i); }
    }

    private void Mine(nint self, string mine) {
        for(var i = asks.Count - 1; i >= 0; i--) {
            var one = asks[i];
            one.On = false;
            if(!Presence.Has(one.Target) && pairs.ByIdent.TryGetValue(one.To, out var again) && again != 0) one.Target = again;
            if(!Presence.Has(one.Target) || pairs.For(one.Target) is not { } remote) {
                if(one.GoneSince < 0) one.GoneSince = Now; else if(Now - one.GoneSince > Grace) asks.RemoveAt(i);
                continue;
            }
            one.GoneSince = -1;
            if(remote.Hand.DeniesMe) { asks.RemoveAt(i); Say(one.WasOn ? $"{one.Name} let go of your hand." : $"{one.Name} declined to hold hands."); continue; }
            if(PassedOut.Me || Mounted(self) || Mounted(one.Target) || carried(self) || carried(one.Target)) { asks.RemoveAt(i); continue; }
            if(Root(self, out var here, out _, out _) && Root(one.Target, out var there, out _, out _) && Vector3.DistanceSquared(here, there) > TooFar * TooFar) {
                if(one.FarSince < 0) one.FarSince = Now; else if(Now - one.FarSince > 2) { asks.RemoveAt(i); Say($"{one.Name} is too far away. You let go."); continue; }
            } else one.FarSince = -1;
            if(!Agreed(remote, mine)) {
                // (their yes gone again, and no word of a no: a gap in what's heard, or they took it back)
                if(one.NoSince < 0) one.NoSince = Now;
                if(Now - one.NoSince > (one.WasOn ? 3 : 60)) { asks.RemoveAt(i); Say(one.WasOn ? $"{one.Name} let go of your hand." : $"{one.Name} didn't answer."); }
                continue;
            }
            // (each holding the other's: one of the two does)
            if(OnMe(remote, mine) && string.CompareOrdinal(mine, one.To) > 0) { asks.RemoveAt(i); continue; }
            (one.NoSince, one.On) = (-1, true);
            if(!one.WasOn) { one.WasOn = true; Say($"You're holding {one.Name}'s hand."); }
            if(Join(self, one.Mine, one.Target, one.Theirs)) with.Add(new(one.Target, remote, one.Mine, one.Theirs, true));
        }
    }

    private void Theirs(nint self, string mine) {
        RemotePlayer? asking = null;
        // (carried, on a mount, passed out: nobody's hand in yours meanwhile, and nobody asks)
        var able = !carried(self) && !PassedOut.Me && !Mounted(self);
        foreach(var remote in pairs.All) {
            if(remote.Owner == 0) continue;
            var (hand, ask) = (remote.Hand, remote.Hand.AsksMe);
            for(var side = 0; side < 2; side++) {
                if(hand.Holds[side] is not { } held || !Presence.Has(remote.Owner) || carried(remote.Owner) || Mounted(remote.Owner)) continue;
                if(held.To == mine) {
                    if(!Agreed(remote, mine)) { ask = true; continue; }
                    if(able && !AskedOf(remote) && Join(remote.Owner, side, self, held.Side)) with.Add(new(remote.Owner, remote, held.Side, side, false));
                } else if(pairs.ByIdent.TryGetValue(held.To, out var whom) && whom != 0 && whom != remote.Owner && pairs.For(whom) is { } other && Presence.Has(whom) && !carried(whom) && !Mounted(whom) &&
                          (other.Hand.Accepts.Contains(remote.Uid) || pairs.IdentOf(remote.Owner) is { Length: > 0 } by && OnMe(other, by))) Join(remote.Owner, side, whom, held.Side);
            }
            if(ask && able && !consents.IAcceptHands(remote.Uid) && !AskedOf(remote) && !consents.HandsToldNo(remote.Uid) && (asking == null || consents.AskedAboutHands(remote.Uid))) asking = remote;
        }
        consents.KeepHandsOnce(remote => OnMe(remote, mine) || remote.Hand.AsksMe || AskedOf(remote));
        if(consents.AskHands(asking)) asks.RemoveAll(a => a.Target == asking!.Owner);
    }

    /// <summary>These two hands in each other, as far as both are free for it.</summary>
    private bool Join(nint a, int aSide, nint b, int bSide) {
        Joint? j = null;
        foreach(var one in joints) {
            if(one.A == a && one.ASide == aSide && one.B == b && one.BSide == bSide && Presence.Number(a) == one.AIs && Presence.Number(b) == one.BIs) { j = one; continue; }
            // (one of them's in somebody else's already)
            if(one.Seen && (one.A == a && one.ASide == aSide || one.B == a && one.BSide == aSide || one.A == b && one.ASide == bSide || one.B == b && one.BSide == bSide)) return false;
        }
        if(j == null) joints.Add(j = new Joint { A = a, B = b, ASide = aSide, BSide = bSide, AIs = Presence.Number(a), BIs = Presence.Number(b) });
        j.Seen = true;
        j.Both = false;
        foreach(var one in joints) if(one != j && one.Seen && (one.A == a && one.B == b || one.A == b && one.B == a)) j.Both = one.Both = true;
        // (further apart than both arms go: down, till you're nearer again)
        if(Shoulder(a, aSide, out var from, out var armA, out _) && Shoulder(b, bSide, out var to, out var armB, out _)) {
            j.Length = armA + armB;
            j.Apart = Vector3.Distance(from, to) > j.Length * Reach + (j.Apart ? .08f : .25f);
        }
        var busy = touches.Busy(a, aSide) || touches.Busy(b, bSide) || touches.Taken(a, aSide) || touches.Taken(b, bSide);
        if(j.Apart || busy || PassedOut.Is(a) || PassedOut.Is(b)) { Part(j); return true; }
        Hold(a, aSide, b, bSide, j.HandA);
        Hold(b, bSide, a, aSide, j.HandB);
        return true;
    }

    private void Hold(nint who, int side, nint whom, int theirs, LeanHand hand) {
        if(hand.Going) hand.PutBack(fromBeside: false);
        if(touches.HandOf(who, side) == hand) return;
        touches.Join(who, side, whom, TouchSpots.HandZone(theirs), hand);
        leans.At(who, side)?.LetGo();
    }

    private void Part(Joint j) {
        if(touches.HandOf(j.A, j.ASide) == j.HandA) j.HandA.LetGo();
        if(touches.HandOf(j.B, j.BSide) == j.HandB) j.HandB.LetGo();
    }

    // ---------------------------------------------------------------- the bone update

    private static unsafe bool Shoulder(nint who, int side, out Vector3 shoulder, out float length, out Vector3 ahead) {
        (shoulder, length, ahead) = (default, 0, default);
        var pose = Pose(who, out _);
        if(pose == null || !Root(who, out var at, out var turn, out var scale)) return false;
        var body = BodyFor(who);
        var s = SideName[side];
        if(!Read(pose, BoneIndex(body, pose, Sided.Bone("j_ude_a_", s)), out var upper, out _) || !Read(pose, BoneIndex(body, pose, Sided.Bone("j_ude_b_", s)), out var elbow, out _) ||
           !Read(pose, BoneIndex(body, pose, Sided.Bone("j_te_", s)), out var wrist, out _)) return false;
        shoulder = at + Vector3.Transform(upper * scale, turn);
        length = (Vector3.Distance(upper, elbow) + Vector3.Distance(elbow, wrist)) * scale.Y;
        ahead = Vector3.Transform(Vector3.UnitZ, turn);
        return float.IsFinite(shoulder.LengthSquared() + length) && length > .01f;
    }

    internal static HoldingArm? Arm(nint who, int side) => Shoulder(who, side, out var at, out var length, out _) && Root(who, out var middle, out _, out _) ? new(at, middle, length) : null;

    /// <summary>Each pair of hands where they meet, as both are posed now.</summary>
    internal void Place() {
        foreach(var j in joints) {
            if(j.Apart || j.HandA.Going || j.HandB.Going || !Presence.Has(j.A) || !Presence.Has(j.B) || touches.HandOf(j.A, j.ASide) != j.HandA) continue;
            if(FarFromCamera(j.A) && FarFromCamera(j.B)) continue;
            if(!Shoulder(j.A, j.ASide, out var a, out var armA, out var aheadA) || !Shoulder(j.B, j.BSide, out var b, out var armB, out var aheadB)) continue;
            if(j.Both) { Face(j, a, armA, aheadA, b, armB); continue; }
            // (the smaller one's hand is the one behind; the same size: whoever's first. Settled once: an arm's a few millimetres longer or shorter as they breathe)
            if(j.First == null || MathF.Abs(armA - armB) > .03f * (armA + armB)) j.First = MathF.Abs(armA - armB) > .002f ? armA < armB : j.A < j.B;
            if(j.First == true) Meet(j.HandA, a, armA, aheadA, j.ASide, j.HandB, b, armB);
            else Meet(j.HandB, b, armB, aheadB, j.BSide, j.HandA, a, armA);
        }
    }

    // (an example pose of the original's: the smaller one's right hand in the taller one's left. X: from the one shoulder to the other, Y up, Z back; in
    // arm lengths)
    private static void Meet(LeanHand one, Vector3 a, float armA, Vector3 aheadA, int side, LeanHand two, Vector3 b, float armB) {
        var x = Horizontal(b - a);
        var apart = x.Length();
        var mirrored = side == 0;
        x = apart > .05f ? x / apart : SafeNormal(Vector3.Cross(aheadA, Vector3.UnitY) * (mirrored ? -1 : 1), Vector3.UnitX);
        var ahead = SafeNormal(Vector3.Cross(Vector3.UnitY, x) * (mirrored ? -1 : 1), Vector3.UnitZ);
        var arm = (armA + armB) / 2;
        var meet = a + x * apart * .55f;
        meet.Y = (a.Y - .573f * armA + (b.Y - 1.014f * armB)) / 2;
        meet = BodyReach.SharedPoint(meet + ahead * .184f * arm, a, armA * Reach, b, armB * Reach, ordered: false);
        Vector3 Way(float px, float py, float pz) => x * px + Vector3.UnitY * py - ahead * pz;
        var faceA = SafeNormal(Way(.602f, .035f, -.798f), ahead);
        // (palm to palm: each lies on the spot between them, from its own side)
        // (a small one's, up to a hand that hangs about as high as their shoulder: the fingers go up into it, not down)
        var hangs = SafeNormal(Way(.406f, -.874f, .268f), -Vector3.UnitY);
        var up = SmoothStep(Math.Clamp((meet.Y - a.Y) / armA * 2 + .8f, 0, 1));
        if(up > 0) { var reaches = SafeNormal(meet - a, hangs); reaches -= faceA * Vector3.Dot(reaches, faceA); hangs = SafeNormal(Vector3.Lerp(hangs, SafeNormal(reaches, hangs), up), hangs); }
        one.Hold(meet, -faceA, hangs, armB > armA * 1.25f ? Small : Clasp);
        two.Hold(meet, faceA, SafeNormal(Way(-.649f, -.758f, -.065f), -Vector3.UnitY), Clasp);
    }

    // (both hands: face to face, between the shoulders on that side, about as high as the waist)
    private static void Face(Joint j, Vector3 a, float armA, Vector3 aheadA, Vector3 b, float armB) {
        var x = SafeNormal(Horizontal(b - a), SafeNormal(Horizontal(aheadA), Vector3.UnitZ));
        var meet = a + (b - a) * (armA / (armA + armB));
        meet.Y = (a.Y - .8f * armA + (b.Y - .8f * armB)) / 2;
        meet = BodyReach.SharedPoint(meet, a, armA * Reach, b, armB * Reach, ordered: true);
        var out_ = Vector3.Cross(Vector3.UnitY, x) * (j.ASide == 0 ? 1 : -1);
        var fingers = SafeNormal(-Vector3.UnitY * .8f + out_ * .5f, -Vector3.UnitY);
        j.HandA.Hold(meet, -x, fingers, Clasp);
        j.HandB.Hold(meet, x, fingers, Clasp);
    }

    // (how far the thumb rises, then which way each finger's three links go, off the palm: round the other's hand)
    private static readonly float[] Small = { 10, 12, 30, 44, 12, 32, 46, 14, 34, 48, 16, 36, 50 };   // (...round one that's a good deal bigger)
    private static readonly float[] Clasp = { 14, 30, 74, 100, 34, 80, 108, 38, 84, 110, 42, 86, 112 };

    // ---------------------------------------------------------------- what pairs are told, and tell

    /// <summary>(In "h") your hand on theirs. Waiting, while they haven't said yes: nobody else shows it.</summary>
    internal int Said(StringBuilder text, int many) {
        foreach(var one in asks) {
            if(many++ > 0) text.Append(',');
            text.Append("{\"s\":").Append(one.Mine).Append(",\"to\":\"").Append(one.To).Append("\",\"z\":").Append(TouchSpots.HandZone(one.Theirs)).Append(one.On ? ",\"w\":0}" : ",\"wt\":1,\"w\":0}");
        }
        return many;
    }

    /// <summary>A hand of theirs, on a hand.</summary>
    internal static void Hear(RemotePlayer remote, JsonElement d) {
        remote.Hand.Holds[0] = remote.Hand.Holds[1] = null;
        if(!d.Says("h", out var list) || list.ValueKind != JsonValueKind.Array) return;
        foreach(var h in list.EnumerateArray()) {
            if(h.ValueKind != JsonValueKind.Object || Int(h, "s", -1) is not ((0 or 1) and var side)) continue;
            var zone = Int(h, "z", -1);
            if((uint)zone < (uint)ZoneDef.All.Length && ZoneDef.All[zone].Kind == ZoneKind.Hand && Str(h, "to") is { Length: > 0 and <= 96 } to) remote.Hand.Holds[side] = (to, zone == TouchSpots.HandZone(0) ? 0 : 1);
        }
    }

    /// <summary>They let go of everything: your hand's off theirs too.</summary>
    internal void HearLetGo(RemotePlayer remote, JsonElement d) {
        var many = Int(d, "lg", -1);
        if(remote.Hand.LetGo >= 0 && many > remote.Hand.LetGo && asks.RemoveAll(a => a.Target == remote.Owner) > 0) Say($"{pairs.NameOf(remote.Owner)} let go of your hand.");
        remote.Hand.LetGo = many;
    }

    private static double Now => clock.Elapsed.TotalSeconds;
}
