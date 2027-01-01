using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace GrabbySlappy;

/// <summary>A pair's hand on somebody, as they say ("h"). Clicked: the spot, the body at rest. Held: where they have a tail they've taken hold of.</summary>
internal sealed record TouchSaid(int Side, string To, int Zone, Vector3? Clicked, int SlapId, float Along, Vector3? Held, bool Chokes);

/// <summary>One hand on somebody: whose, on whom, and where that is on them - kept as the bones there have it, so it goes with them.</summary>
internal sealed class BodyTouch {
    internal required nint Who, On;
    internal required int Side, Zone;
    internal uint WhoIs, OnIs;                            // (by address: that may be somebody else by now)
    internal bool Here => Presence.Has(Who) && Presence.Has(On) && Presence.Number(Who) == WhoIs && Presence.Number(On) == OnIs;
    internal required LeanHand Hand;
    internal SkinCloud? Cloud;
    internal int Vertex = -1;
    internal string Bone = string.Empty;
    internal Vector3 At, Out, Fingers, Along;             // (the bone's own space; At, with a point of the skin: off that, turned with the bone)
    internal float T;                                     // (a tail: how far along it)
    internal Vector3? Pulled;                             // (...and where it's pulled to: their model space)
    internal int SlapId;
    internal Vector3 LaySpot, LayShoulder;                // (last time: Calm)
    internal TouchSaid? Said;                             // (a pair's: what it was made for)
    internal bool Slap => SlapId != 0;
    internal bool IsTail => Zone == TouchSpots.Tail && !Hover;
    internal bool Hover;                                  // (on its way over where no hand goes: held off it, only while the button's down - never put down, kept or slapped there)
    internal (int Zone, Vector3 Spot)? Stood;             // (...where it last lay before that: what pairs are told)
    internal Vector3 Weighed, WeighedOut;                 // (where, at rest, every way for the hand to lie was last gone through)
    internal bool Join { get; init; }                     // (in their hand: HeldHands.cs says where, and till when)
    internal BodyTouch? Before;                           // (a slap: what that hand held, to be taken again after)
}

/// <summary>Hands on people: yours, by the mouse (TouchPicker.cs), and your pairs', as they say. The arm's the props' (PropHands), as with a hand on a table;
/// here it's where on whom it lies, what it does to them, and what's said and heard of it. Never on the bust or the pelvis (TouchSpots.cs): not yours, and
/// a pair's there isn't shown.</summary>
internal sealed class PeopleHands(Settings config, Pairs pairs, Consents consents, Props props, PropPack propPack, PropHands propHands, LeanPoses poses, LeanPlans plans, SkinNow skinNow,
    Leans leans, TailTugs tugs, Staggers staggers, Sounds sounds) {
    internal const float Slack = .06f;                    // (metres short that don't show)
    private const float Follows = .30f;                   // (a pair's: further off than this from what they hold, it isn't shown)
    private readonly Dictionary<(nint Who, int Side), BodyTouch> on = new();
    private readonly Dictionary<string, (long From, int Many)> heard = new();
    private readonly HashSet<nint> looked = new();
    private readonly List<int> round = new();             // (Plan's: kept from one to the next)
    private readonly List<Vector3> points = new(), faces = new();
    private int slaps = Random.Shared.Next(1, 1 << 20);
    private nint me;

    internal bool Any => on.Count > 0 || tugs.Any;
    /// <summary>They all just lie there, on people who hardly move: worked out some thirty times a second and carried on in between, like everything else
    /// (Between.cs). One on its way, a slap, a tail pulled about, somebody dancing: every frame.</summary>
    internal bool Rests => rests && on.Count > 0 && stood.Rests;
    /// <summary>...or are in each other's, and stay there, wherever the two go.</summary>
    internal bool Steady => on.Count > 0 && (Rests || joined && stood.Steady);
    private bool joined;
    private readonly StandStill stood = new();           // (those hand in hand: both of them)
    private bool rests;
    /// <summary>It's all over with: turned off, elsewhere.</summary>
    internal Action? Cleared { private get; set; }
    /// <summary>That arm has somebody in it, or round whoever carries them.</summary>
    internal Func<nint, int, bool> Taken { get; set; } = static (_, _) => false;
    private long restsFrom;
    /// <summary>One on its way or coming off, a slap: worked out every frame.</summary>
    internal bool Lively { get { if(tugs.Lively) return true; foreach(var t in on.Values) if(t.Slap || t.Hand.Going) return true; return false; } }
    internal LeanHand? HandOf(nint who, int side) => on.TryGetValue((who, side), out var one) ? one.Hand : null;
    internal BodyTouch? Of(nint who, int side) => on.GetValueOrDefault((who, side));
    internal bool Holds(nint who, int side) => on.TryGetValue((who, side), out var one) && !one.Hand.Going;
    internal void Owners(HashSet<nint> owners) { foreach(var key in on.Keys) owners.Add(key.Who); }
    internal void Forget(nint who, int side) => on.Remove((who, side));
    /// <summary>That hand's on somebody, other than in their hand.</summary>
    internal bool Busy(nint who, int side) => on.TryGetValue((who, side), out var one) && !one.Join && !one.Hand.Going;
    internal bool InHand(nint who, int side) => on.TryGetValue((who, side), out var one) && one.Join && !one.Hand.Going;
    internal void Join(nint who, int side, nint whom, int zone, LeanHand hand) {
        props.SceneNow();                                 // (the arms are posed with the props)
        on[(who, side)] = new BodyTouch { Who = who, On = whom, WhoIs = Presence.Number(who), OnIs = Presence.Number(whom), Side = side, Zone = zone, Hand = hand, Join = true };
        (rests, restsFrom) = (false, Environment.TickCount64 + 250);
    }
    /// <summary>The hands in each other's: where they meet, and what's said of them.</summary>
    internal Action? Joins { private get; set; }
    internal Func<StringBuilder, int, int>? JoinsSaid { private get; set; }
    internal void Clear() { on.Clear(); tugs.Clear(); heard.Clear(); rests = false; Cleared?.Invoke(); }

    internal void LetGo(int side) { if(me == 0 || !on.TryGetValue((me, side), out var one) || one.Join) return; if(one.Slap) one.Before = null; else one.Hand.LetGo(); }
    /// <summary>All of yours, your copy's in GPose and your own, back there, as well: nothing that a slap was to give back either.</summary>
    internal void LetGo() {
        foreach(var one in on.Values) if(!one.Hand.Theirs && !one.Join) { if(one.Slap) one.Before = null; else one.Hand.LetGo(); }
    }

    /// <summary>Their Touch is off for you.</summary>
    internal bool Refused(nint who) => consents.Touch.TouchRefused(who);

    // ---------------------------------------------------------------- put there

    /// <summary>How a hand would lie on that spot. Null: it can't be told yet - their skin, or the hand, isn't known.</summary>
    private (LeanHand Plan, LeanSpot Spot)? Plan(nint who, int side, nint on, SkinCloud? cloud, int vertex, float t, bool tail, Vector3 near = default, bool hover = false) {
        if(!propPack.Ready()) return null;
        props.SceneNow();
        if(!propHands.RpTrack(who) || propHands.RpArmOf(who, side) is not { } arm || !Root(on, out var rootAt, out var rootTurn, out var rootScale)) return null;
        LeanSpot spot;
        if(tail) {
            if(tugs.Spot(on, null, t) is not { } there) return null;
            var way = Vector3.Transform(there.Along, rootTurn);
            var facing = SafeNormal(Vector3.Cross(way, Vector3.Cross(Root(who, out var from, out _, out _) ? from - rootAt : Vector3.UnitZ, way)), Vector3.UnitY);
            spot = new LeanSpot(rootAt + Vector3.Transform(there.At * rootScale, rootTurn), facing, Array.Empty<Vector3>(), Array.Empty<Vector3>(), .019f * MathF.Max(rootScale.Y, .3f), way);
        } else {
            if(cloud == null || !PointNow(on, cloud, vertex, out var at, out var out_)) return null;
            if(hover) return Over(who, on, cloud, vertex, at, out_, rootAt, rootTurn, rootScale) is { } over && plans.LeanPlan(who, side, arm, over, 0, near) is { } above ? (above, over) : null;
            // (what's round it: the fingers close on that)
            points.Clear(); faces.Clear();
            cloud.Blocks.Round(cloud, cloud.Vertices[vertex].Rest, .15f, round);
            unsafe {
                var (pose, body) = ((PoseView)Pose(on, out _), BodyFor(on));
                foreach(var i in round) {
                    var v = cloud.Vertices[i];
                    if(who == on && TouchSpots.ArmOf(cloud, v, side) || !skinNow.SkinPointNow(body, pose, cloud, v, out var p, out var n)) continue;
                    n = Vector3.Transform(n, rootTurn);
                    if(Vector3.Dot(n, out_) < -.2f) continue;
                    points.Add(rootAt + Vector3.Transform(p * rootScale, rootTurn)); faces.Add(n);
                    if(points.Count == 420) break;
                }
            }
            spot = new LeanSpot(at, out_, points.ToArray(), faces.ToArray());
        }
        return plans.LeanPlan(who, side, arm, spot, 0, near) is { } plan ? (plan, spot) : null;
    }

    private const float Off = .06f;                     // (metres between the palm and whatever sticks out furthest there)
    /// <summary>Over a part no hand goes on: a flat open hand, straight out from the spine and clear of all there is round the spot. (Not along the skin's own
    /// facing: between the legs, under the bust that'd be into them.)</summary>
    private unsafe LeanSpot? Over(nint who, nint on, SkinCloud cloud, int vertex, Vector3 at, Vector3 facing, Vector3 rootAt, Quaternion rootTurn, Vector3 rootScale) {
        if(!BoneWorld(on, "j_kosi", out var hips, out _) || !BoneWorld(on, "j_kubi", out var neck, out _)) return null;
        var scale = MathF.Max(rootScale.Y, .05f);
        var spine = SafeNormal(neck - hips, Vector3.UnitY);
        Vector3 Level(Vector3 way) => way - spine * Vector3.Dot(way, spine);
        var ahead = SafeNormal(Level(Vector3.Transform(Vector3.UnitZ, rootTurn)), Vector3.UnitZ);
        var out_ = Level(at - hips);
        // (right by the middle: in front or behind, by which way it faces)
        out_ = out_.Length() > .05f * scale ? Vector3.Normalize(out_) : Vector3.Dot(facing, ahead) < 0 ? -ahead : ahead;
        cloud.Blocks.Round(cloud, cloud.Vertices[vertex].Rest, .15f, round);
        var (pose, body, high) = ((PoseView)Pose(on, out _), BodyFor(on), 0f);
        foreach(var i in round)
            if(!(who == on && TouchSpots.ArmBone(TouchSpots.MainBone(cloud, cloud.Vertices[i]))) && skinNow.SkinPointNow(body, pose, cloud, cloud.Vertices[i], out var p, out _))
                high = MathF.Max(high, Vector3.Dot(rootAt + Vector3.Transform(p * rootScale, rootTurn) - at, out_));
        return new LeanSpot(at + out_ * (MathF.Min(high, .25f * scale) + Off * scale), out_, Array.Empty<Vector3>(), Array.Empty<Vector3>());
    }

    private unsafe bool PointNow(nint who, SkinCloud cloud, int vertex, out Vector3 at, out Vector3 facing) {
        (at, facing) = (default, default);
        if((uint)vertex >= (uint)cloud.Vertices.Count || !Root(who, out var rootAt, out var rootTurn, out var rootScale)) return false;
        var pose = Pose(who, out _);
        if(pose == null || !skinNow.SkinPointNow(BodyFor(who), pose, cloud, cloud.Vertices[vertex], out var model, out var normal)) return false;
        (at, facing) = (rootAt + Vector3.Transform(model * rootScale, rootTurn), Vector3.Transform(normal, rootTurn));
        return true;
    }

    /// <summary>Kept as that bone of theirs has it.</summary>
    private bool Fix(BodyTouch t) {
        if(t.IsTail) { if(tugs.Spot(t.On, null, t.T) is not { } there) return false; t.Bone = there.Bone; }
        else t.Bone = t.Cloud != null && (uint)t.Vertex < (uint)t.Cloud.Vertices.Count ? TouchSpots.MainBone(t.Cloud, t.Cloud.Vertices[t.Vertex]) : string.Empty;
        // (over them: with the body itself, not with what swings on it)
        if(t.Hover && !t.Bone.StartsWith("j_asi", StringComparison.Ordinal)) t.Bone = t.Cloud!.Rest.TryGetValue("j_sebo_b", out var middle) && t.Cloud.Vertices[t.Vertex].Rest.Y > middle.At.Y ? "j_sebo_b" : "j_kosi";
        if(!BoneWorld(t.On, t.Bone, out var at, out var turn)) return false;
        var from = at;
        if(!t.IsTail && !t.Hover && !PointNow(t.On, t.Cloud!, t.Vertex, out from, out _)) return false;
        var back = Quaternion.Inverse(turn);
        (t.At, t.Out, t.Fingers, t.Along) = (Vector3.Transform(t.Hand.At - from, back), Vector3.Transform(t.Hand.Out, back), Vector3.Transform(t.Hand.Fingers, back), Vector3.Transform(t.Hand.Along, back));
        return true;
    }

    private static bool BoneWorld(nint who, string bone, out Vector3 at, out Quaternion turn) {
        (at, turn) = (default, Quaternion.Identity);
        if(bone.Length == 0 || !Root(who, out var rootAt, out var rootTurn, out var rootScale) || !CurrentTransform(who, BodyFor(who), bone, out var model, out var its, out _)) return false;
        (at, turn) = (rootAt + Vector3.Transform(model * rootScale, rootTurn), Quaternion.Normalize(rootTurn * its));
        return true;
    }

    /// <summary>That hand onto that spot of somebody: a slap, or to stay there. Short: how much too far it is (metres). Null: not known yet, try again.</summary>
    internal float? Put(nint who, int side, nint whom, SkinCloud? cloud, int vertex, int zone, bool slap, TouchSaid? said = null, bool hover = false) {
        if(hover) (zone, slap) = (ZoneDef.SkinZone, false);
        if(hover && (cloud == null || vertex < 0)) return null;
        // (asked again here: a step nearer first, a moment's wait for their skin - and wherever it's asked from)
        if(cloud != null && vertex >= 0 && ((uint)vertex >= (uint)cloud.Vertices.Count || !hover && TouchSpots.OffLimits(cloud, cloud.Vertices[vertex])) || said == null && whom != who && Refused(whom)) return float.PositiveInfinity;
        var tail = zone == TouchSpots.Tail;
        var t = said?.Along ?? 0;
        if(tail && cloud != null && vertex >= 0 && PointNow(whom, cloud, vertex, out var near, out _) && Root(whom, out var rootAt, out var rootTurn, out var rootScale))
            t = tugs.Spot(whom, Vector3.Transform(near - rootAt, Quaternion.Inverse(rootTurn)) / rootScale)?.T ?? t;
        var had = on.GetValueOrDefault((who, side));
        // (slid a little way along them: the hand stays about as it lies. A good bit further, or round a corner, every way for it is gone through again)
        var slid = !slap && !tail && !hover && had is { Slap: false, IsTail: false, Hover: false, Hand.Going: false } && had.On == whom && had.Cloud == cloud && cloud != null && had.WeighedOut != Vector3.Zero &&
            Vector3.DistanceSquared(had.Weighed, cloud.Vertices[vertex].Rest) < .06f * .06f && Vector3.Dot(had.WeighedOut, cloud.Vertices[vertex].RestNormal) > .94f;
        var plan = slid ? Plan(who, side, whom, cloud, vertex, t, tail, had!.Hand.Fingers) : null;
        if(plan is not { Plan.Short: <= 0 }) (plan, slid) = (Plan(who, side, whom, cloud, vertex, t, tail, hover: hover), false);
        if(plan is not { } made) return null;
        if(said == null && made.Plan.Short > Slack) return made.Plan.Short;
        // (over there from where it is, if it's on somebody already)
        var hand = !slap && had is { Slap: false, Hand.Going: false } ? had.Hand : new LeanHand { Theirs = said != null };
        hand.Take(made.Plan, made.Spot);
        var one = new BodyTouch { Who = who, On = whom, WhoIs = Presence.Number(who), OnIs = Presence.Number(whom), Side = side, Zone = zone, Hand = hand, Cloud = cloud, Vertex = vertex, T = t, Said = said, Hover = hover };
        if(hover && had is { Slap: false, IsTail: false, Hand.Going: false } && had.On == whom) one.Stood = had.Hover ? had.Stood : had.Cloud is { } its ? (had.Zone, its.Vertices[had.Vertex].WireRest) : null;
        if(!tail && cloud != null) (one.Weighed, one.WeighedOut) = slid ? (had!.Weighed, had.WeighedOut) : (cloud.Vertices[vertex].Rest, cloud.Vertices[vertex].RestNormal);
        if(!Fix(one)) return null;
        if(slap) {
            one.Before = had is { Slap: false, Hand.Going: false } ? had : had is { Slap: true } ? had.Before : null;
            if(said != null) one.Before = null;            // (they say themselves what it's on after)
            one.SlapId = said?.SlapId ?? ++slaps; hand.Swings(new SlapSwing(one.SlapId));
        }
        on[(who, side)] = one;
        (rests, restsFrom) = (false, Environment.TickCount64 + 250);
        if(leans.At(who, side) is { } lean) lean.LetGo();
        return 0;
    }

    // ---------------------------------------------------------------- the UI, every frame

    internal void Update() {
        me = SelfActor()?.Address ?? 0;
        if(!config.Enabled || BetweenAreas) { Clear(); return; }
        foreach(var remote in pairs.All) if(remote.Owner != 0 && Presence.Has(remote.Owner)) for(var side = 0; side < 2; side++) Theirs(remote, side);
        if(on.Count == 0) return;
        var dt = Math.Clamp(lastDt, 0, .1f);
        using var lent = Spare.List(on, out var now);
        foreach(var (key, t) in now) {
            if(!t.Here) { on.Remove(key); continue; }
            if(t.Join) { if(t.Hand.Going && (t.Hand.FadeOut(dt) || propHands.RpArmOf(t.Who, t.Side) is null or { Weight: <= 0 })) on.Remove(key); continue; }
            if(t.Slap) {
                // (their Touch turned off as it was on its way)
                var off = t.Hand.Slap is { Hit: false } && !Allowed(t);
                if(!off && t.Hand.Slap is not { Over: true }) continue;
                // (what that hand held before: there again, if it still may be)
                if(t.Before is { Here: true, Hover: false } before && Allowed(before)) { before.Hand.PutBack(fromBeside: true); on[key] = before; }
                else if(off) CallOff(t);
                else on.Remove(key);
                continue;
            }
            var arm = propHands.RpArmOf(t.Who, t.Side);
            if(t.Hand.Going) { if(t.Hand.FadeOut(dt) || arm is null or { Weight: <= 0 }) on.Remove(key); continue; }
            if(t.Hand.Theirs && pairs.For(t.Who) == null) { t.Hand.LetGo(); continue; }   // (no pair of yours any more)
            // (their Touch turned off meanwhile; walked off, turned away)
            if(!Allowed(t) || Taken(t.Who, t.Side)) { t.Hand.LetGo(); continue; }
            if(!t.Hand.Theirs && arm is { } its && LeanPoses.LeanArm(t.Who, t.Side, its) is { } b) {
                var far = Vector3.Distance(poses.LeanWristOf(t.Who, t.Hand, its, b), b.Shoulder) - its.Length * b.Scale;
                t.Hand.OutOfReach(far > .12f || Vector3.Transform(t.Hand.At - b.Shoulder, Quaternion.Inverse(b.Frame)).Z < -.40f * its.Length * b.Scale, dt);
            }
        }
    }

    /// <summary>(One of yours) nobody's turned their Touch off for it.</summary>
    private bool Allowed(BodyTouch t) => t.Hand.Theirs || t.On == t.Who || !Refused(t.On);

    /// <summary>A pair's hand, as they last said.</summary>
    private void Theirs(RemotePlayer remote, int side) {
        var said = Taken(remote.Owner, side) ? null : remote.Grabs.Touch[side];
        var has = on.GetValueOrDefault((remote.Owner, side));
        if(has is { Join: true, Hand.Going: false } && said == null) return;
        if(has is { Join: true }) has = null;
        // (first of all, whatever they say now: one that may not be there any more)
        if(has is { Hand.Going: false } && has.On != 0 && !May(remote, has.On)) {
            if(!has.Slap) has.Hand.LetGo(); else CallOff(has);
        }
        if(said == null || Whom(remote, said) is not (not 0 and var whom) || !Presence.Has(whom) || !May(remote, whom)) {
            if(has is { Slap: false, Hand.Going: false }) has.Hand.LetGo();
            return;
        }
        if(has != null && ReferenceEquals(has.Said, said)) {
            // (further from what they hold than an arm goes: one of the two isn't where they have them)
            if(!has.Slap && propHands.RpArmOf(remote.Owner, side) is { } its && LeanPoses.LeanArm(remote.Owner, side, its) is { } b && Vector3.Distance(has.Hand.At, b.Shoulder) > Reaches(its, b.Scale)) has.Hand.LetGo();
            return;
        }
        // (the same slap, told again)
        if(said.SlapId != 0 && has is { Slap: true } && has.SlapId == said.SlapId) return;
        if(said.SlapId != 0 && remote.Grabs.Slapped[side] == said.SlapId) return;
        var clock_ = clock.Elapsed.TotalSeconds;
        if(clock_ - remote.Grabs.TouchTried[side] < .05) return;
        remote.Grabs.TouchTried[side] = clock_;
        RequestSkin(whom);
        RequestSkin(remote.Owner);
        var tail = said.Zone == TouchSpots.Tail;
        var cloud = Skin(whom);
        if(cloud == null && !tail) return;
        var vertex = tail ? -1 : said.Clicked is { } rest ? TouchSpots.Nearest(cloud!, rest, said.Zone) : TouchSpots.Middle(cloud!, said.Zone);
        if(!tail && (vertex < 0 || TouchSpots.OffLimits(cloud!, cloud!.Vertices[vertex]))) { if(has is { Slap: false }) has.Hand.LetGo(); return; }
        // (the tail in the same hand still, pulled about: no need to take hold of it anew)
        if(tail && said.SlapId == 0 && has is { IsTail: true, Slap: false, Hand.Going: false } same && same.On == whom && MathF.Abs(same.T - said.Along) < .02f) { same.Said = said; same.Pulled = Pulled(said, whom); return; }
        // (not from over there: once one of them's nearer)
        props.SceneNow();
        if(!propHands.RpTrack(remote.Owner)) return;
        if(said.SlapId == 0 && propHands.RpArmOf(remote.Owner, side) is { } far && LeanPoses.LeanArm(remote.Owner, side, far) is { } from && SpotOf(whom, tail ? null : cloud, vertex, said.Along) is { } spot &&
            Vector3.Distance(spot, from.Shoulder) > Reaches(far, from.Scale) - .08f * from.Scale) { if(has is { Slap: false, Hand.Going: false }) has.Hand.LetGo(); return; }
        if(Put(remote.Owner, side, whom, cloud, vertex, said.Zone, said.SlapId != 0, said) != 0) return;
        if(said.SlapId != 0) remote.Grabs.Slapped[side] = said.SlapId;
        if(on.TryGetValue((remote.Owner, side), out var made) && tail) made.Pulled = Pulled(said, whom);
    }

    private static float Reaches(in RpArmView arm, float scale) => (1.15f * arm.Length + Follows) * scale;

    private Vector3? SpotOf(nint whom, SkinCloud? cloud, int vertex, float along) {
        if(cloud != null) return PointNow(whom, cloud, vertex, out var at, out _) ? at : null;
        return tugs.Spot(whom, null, along) is { } tail && Root(whom, out var rootAt, out var rootTurn, out var rootScale) ? rootAt + Vector3.Transform(tail.At * rootScale, rootTurn) : null;
    }

    /// <summary>A slap that isn't to land after all: the hand goes down again from where it is.</summary>
    private static void CallOff(BodyTouch slap) {
        if(slap.Hand.Slap is not { Hit: false }) return;
        slap.SlapId = 0;
        slap.Before = null;
        slap.Hand.NoSlap();
    }

    private static Vector3? Pulled(TouchSaid said, nint whom) => said.Held is { } held && TailTugs.Base(whom, out var at, out var turn) ? at + Vector3.Transform(held, turn) : null;

    private nint Whom(RemotePlayer remote, TouchSaid said) => said.To == "self" ? remote.Owner : said.To == Presence.MyIdent() ? me : pairs.ByIdent.GetValueOrDefault(said.To);

    /// <summary>Whether a pair's hand on that one is shown at all.</summary>
    private bool May(RemotePlayer remote, nint whom) {
        if(whom == remote.Owner) return true;
        if(whom == me) return consents.Touch.PairTouchAllowed(remote.Uid);
        return pairs.For(whom) is not { } theirs || pairs.IdentOf(remote.Owner) is not { Length: > 0 } by || !theirs.Consent.Refuses(by);
    }

    // ---------------------------------------------------------------- the bone update

    /// <summary>(Before the hands) each where it lies on them, as they're posed now.</summary>
    internal void Place() {
        tugs.Free();
        foreach(var t in on.Values) if(t is { IsTail: true, Slap: false, Hand.Going: false, Here: true }) tugs.Hold(t.On, t.T, t.Pulled);
        tugs.Apply();
        if(on.Count == 0) return;
        Joins?.Invoke();
        looked.Clear();
        foreach(var t in on.Values) {
            if(t.Join || t.Hand.Going || !t.Here) continue;
            if(looked.Add(t.On)) skinNow.Forget(t.On);
            if(!BoneWorld(t.On, t.Bone, out var at, out var turn)) continue;
            if(!t.IsTail && !t.Hover && !PointNow(t.On, t.Cloud!, t.Vertex, out at, out _)) continue;
            t.Hand.Ride(at + Vector3.Transform(t.At, turn), Vector3.Transform(t.Out, turn), Vector3.Transform(t.Fingers, turn), Vector3.Transform(t.Along, turn));
        }
        Calm();
    }

    private const float Slow = .20f;                      // (m/s: what's carried on in between is off by a hair at that)
    private void Calm() {
        var (still, dt) = (!tugs.Lively, MathF.Max(lastDt, .001f));
        joined = !tugs.Any;
        stood.Begin();
        foreach(var t in on.Values) {
            if(t.Join) stood.Add(t.Who); else joined = false;
            // (where it lies against them, and their shoulder against themselves)
            var has = Root(t.Who, out var rootAt, out var rootTurn, out _) && propHands.RpArmOf(t.Who, t.Side) is { Weight: >= 1 };
            var spot = has ? Vector3.Transform(t.Hand.At - rootAt, Quaternion.Inverse(rootTurn)) : default;
            var shoulder = propHands.RpArmOf(t.Who, t.Side)?.Shoulder ?? default;
            var there = has && t.Hand.Shown && !t.Hand.Going && Vector3.DistanceSquared(t.Hand.ShownAt, t.Hand.At) < .01f * .01f;
            if(t.Join && !there) stood.Stirs();
            still &= has && !t.Slap && !t.Hand.Going && t.Hand.Shown && Vector3.DistanceSquared(t.Hand.ShownAt, t.Hand.At) < .002f * .002f &&
                Vector3.Distance(spot, t.LaySpot) < Slow * dt && Vector3.Distance(shoulder, t.LayShoulder) < Slow * dt;
            (t.LaySpot, t.LayShoulder) = (spot, shoulder);
        }
        stood.End();
        var now = Environment.TickCount64;
        if(!still) restsFrom = now + 250;
        rests = still && now >= restsFrom;
    }

    /// <summary>(The arm posed on the spot) a slap: swung back from there, or landing just now.</summary>
    internal void Landed(nint who, int side) {
        if(!on.TryGetValue((who, side), out var t) || !t.Here || !Root(who, out var stands, out _, out _)) return;
        var spot = t.Hand.At;
        var push = SafeNormal(-t.Hand.Out * .7f + SafeNormal(new Vector3(spot.X - stands.X, 0, spot.Z - stands.Z), -t.Hand.Out) * .3f, -t.Hand.Out);
        if(Heard(who)) sounds.PlaySlap(spot, .9f, who == me ? 0 : who);
        if(t.IsTail) { if(Root(t.On, out _, out var turn, out _)) tugs.Knock(t.On, t.T, Vector3.Transform(push, Quaternion.Inverse(turn)) * 1.4f); return; }
        if(t.On == who) return;
        var far = Knocks(t);
        if(far > 0) staggers.KnockBack(t.On, spot + push * 4, far);
    }

    /// <summary>How far it bends them, degrees: the head most, an arm hardly, a leg not at all.</summary>
    private static float Knocks(BodyTouch t) {
        if(t.Cloud == null) return 0;
        if(t.Zone != ZoneDef.SkinZone || t.Cloud.Vertices[t.Vertex].Area == TouchArea.Hair || HeadBone(t.Bone) || t.Bone.StartsWith("j_kubi", StringComparison.Ordinal)) return 9;
        return t.Bone.StartsWith("j_asi", StringComparison.Ordinal) ? 0 : t.Bone.StartsWith("j_sebo", StringComparison.Ordinal) ? 6 : 4;
    }

    /// <summary>Their slaps: a few a second at most, however many come.</summary>
    private bool Heard(nint who) {
        if(who == me || pairs.For(who) is not { } remote) return true;
        var now = Environment.TickCount64;
        var had = heard.GetValueOrDefault(remote.Uid);
        if(now - had.From > 1000) had = (now, 0);
        heard[remote.Uid] = (had.From, had.Many + 1);
        return had.Many < 5;
    }

    // ---------------------------------------------------------------- what pairs are told, and tell

    /// <summary>"h": what your hands are on (empty: nobody). It has to be there: without it an original doesn't read the state at all.</summary>
    internal void State(StringBuilder text) {
        text.Append(",\"h\":[");
        var many = 0;
        if(me != 0 && !Client.IsGPosing)
            for(var side = 0; side < 2; side++) {
                if(!on.TryGetValue((me, side), out var t) || t.Join || !t.Here || !Allowed(t) || t.Hand.Going || t.Hand.Slap is { Hit: true }) continue;
                var to = t.On == me ? "self" : pairs.IdentOf(t.On);
                if(to.Length == 0) continue;
                // (in the original's own words, which have none for this: where it last lay, if it lay anywhere. Never that it's on those parts)
                if(t.Hover) {
                    if(t.Stood is not { } lay) continue;
                    if(many++ > 0) text.Append(',');
                    text.Append("{\"s\":").Append(side).Append(",\"to\":\"").Append(to).Append("\",\"z\":").Append(lay.Zone).Append(",\"c\":[").Append(F(lay.Spot.X)).Append(',').Append(F(lay.Spot.Y)).Append(',').Append(F(lay.Spot.Z)).Append("],\"w\":0}");
                    continue;
                }
                if(many++ > 0) text.Append(',');
                text.Append("{\"s\":").Append(side).Append(",\"to\":\"").Append(to).Append("\",\"z\":").Append(t.Zone);
                if(t.Slap) text.Append(",\"sl\":").Append(t.SlapId);
                if(t.IsTail) {
                    text.Append(",\"g\":").Append(F(MathF.Round(t.T * 50) / 50));
                    if(!t.Slap) text.Append(HeldState(t));
                } else if(t.Cloud is { } cloud) {
                    var rest = cloud.Vertices[t.Vertex].WireRest;
                    text.Append(",\"c\":[").Append(F(rest.X)).Append(',').Append(F(rest.Y)).Append(',').Append(F(rest.Z)).Append(']');
                }
                text.Append(",\"w\":0}");
            }
        if(me != 0 && !Client.IsGPosing) JoinsSaid?.Invoke(text, many);
        text.Append(']');
    }

    /// <summary>A tail: where your hand has it, off the bone it hangs from, and that it has it.</summary>
    private static string HeldState(BodyTouch t) {
        if(!Root(t.On, out var at, out var turn, out var scale) || !TailTugs.Base(t.On, out var baseAt, out var baseTurn)) return string.Empty;
        var model = Vector3.Transform(t.Hand.At - at, Quaternion.Inverse(turn)) / scale;
        // (to 5 mm: a hand resting on it sends nothing new)
        var spot = Vector3.Transform(model - baseAt, Quaternion.Inverse(baseTurn));
        spot = new Vector3(MathF.Round(spot.X / .005f), MathF.Round(spot.Y / .005f), MathF.Round(spot.Z / .005f)) * .005f;
        return $",\"hd\":[{F(spot.X)},{F(spot.Y)},{F(spot.Z)}],\"hk\":1";
    }

    internal static void Receive(RemotePlayer remote, JsonElement d) {
        HeldHands.Hear(remote, d);
        var said = new TouchSaid?[2];
        if(d.Says("h", out var list) && list.ValueKind == JsonValueKind.Array)
            foreach(var h in list.EnumerateArray()) {
                if(h.ValueKind != JsonValueKind.Object || Int(h, "s", -1) is not (0 or 1)) continue;
                var side = Int(h, "s", -1);
                var zone = Int(h, "z", -1);
                if((uint)zone >= (uint)ZoneDef.All.Length || Int(h, "wt", 0) == 1) continue;
                Vector3? Spot(string word) => h.TryGetProperty(word, out var v) && Vec(v, 0, 3) is { } at && at.Length() < 5 ? at : null;
                var along = h.TryGetProperty("g", out var g) && g.NumSingle(out var t) && float.IsFinite(t) ? Math.Clamp(t, 0, 1) : .5f;
                said[side] = new TouchSaid(side, Str(h, "to"), zone, Spot("c"), Int(h, "sl", 0), along, Spot("hd"), h.TryGetProperty("sq", out var sq) && sq.NumSingle(out var hard) && hard > 0);
            }
        for(var side = 0; side < 2; side++) {
            // (a hand on a hand: that's holding hands, HeldHands.cs - and what's never shown on anybody)
            if(said[side] is { } one && (ZoneDef.All[one.Zone].Kind == ZoneKind.Hand || TouchSpots.NeverZone(ZoneDef.All[one.Zone].Kind) || one.Chokes || one.To.Length == 0)) said[side] = null;
            if(said[side] != remote.Grabs.Touch[side]) remote.Grabs.Touch[side] = said[side];
        }
    }

    /// <summary>Whether what a pair's hand is on is a part of you that's never touched here: they're told no for it (Refusals.cs).</summary>
    internal bool Oversteps(JsonElement d, string mine) {
        if(!d.Says("h", out var list) || list.ValueKind != JsonValueKind.Array) return false;
        foreach(var h in list.EnumerateArray()) {
            if(h.ValueKind != JsonValueKind.Object || Str(h, "to") != mine || (uint)Int(h, "z", -1) >= (uint)ZoneDef.All.Length) continue;
            var zone = Int(h, "z", -1);
            if(TouchSpots.NeverZone(ZoneDef.All[zone].Kind) || h.TryGetProperty("sq", out var sq) && sq.NumSingle(out var hard) && hard > 0) return true;
            if(ZoneDef.All[zone].Kind is not (ZoneKind.Skin or ZoneKind.Body or ZoneKind.Belly) || !h.TryGetProperty("c", out var c) || Vec(c, 0, 3) is not { } spot || Skin(me) is not { } cloud) continue;
            if(TouchSpots.Nearest(cloud, spot, zone) is >= 0 and var vertex && TouchSpots.OffLimits(cloud, cloud.Vertices[vertex])) return true;
        }
        return false;
    }
}
