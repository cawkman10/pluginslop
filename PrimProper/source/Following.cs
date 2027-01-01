using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Game.ClientState.Objects.Types;

namespace GrabbySlappy;

/// <summary>Walked by the game's own movement input, never put anywhere: after a pair who leads you by the hand or carries you, to where they want you - and, by
/// yourself, to your seat, to a kart, round a pool table. Any key of yours takes over, but for one who's carried: they go where they're carried.</summary>
internal sealed class Following(Settings config, Walker walker, Pairs pairs, HeldHands held, Carrying carrying, Leading leading, LetGoOfAll letGo, Func<Vector3?> seat, Func<float> faces) {
    private nint owner;
    private DateTime since, notWalkedSince;
    private bool catchingUp, jumped;
    private float? turnOffset;
    private readonly List<Vector3> trail = new();
    private DateTime trailAt;
    private readonly Late late = new();

    /// <summary>Whom you walk after.</summary>
    internal nint Owner => owner;
    /// <summary>Nothing to do here: nobody to walk after or to walk slowly for, no seat to go to.</summary>
    internal bool Idle => owner == 0 && held.With.Count == 0 && !held.Any && !carrying.CarryingNow && carrying.CarriedBy == 0;
    internal bool Together => owner != 0 || held.With.Count > 0 || carrying.CarryingNow || carrying.CarriedBy != 0;
    internal StandardWhy Why => (owner != 0 ? StandardWhy.Following : 0) | (carrying.CarryingNow ? StandardWhy.Carrying : 0);

    internal void Tick() {
        walker.StartHook();
        var carried = carrying.CarriedBy != 0 && config.Enabled && !Client.IsGPosing && !NoFollowHere;
        var locked = carried && Walked();
        var slow = config.WalkWhenHolding && (held.With.Count > 0 || carrying.CarryingNow);
        var pace = slow ? WalkPace.Walk : WalkPace.Restore;
        if(NoFollowHere || !walker.IsOn || Client.IsGPosing || SelfActor() is not { } self) { End(); Go(null, float.NaN); return; }
        if(!SelfRiding() && !letGo.JustNow && Leader(self) is { } remote) {
            var lead = remote.Walk.Lead!;
            if(owner != remote.Owner) { End(); owner = remote.Owner; wanted = leading.GiveUp(owner); }
            if(remote.Walk.ClaimAt > since || since == default) since = remote.Walk.ClaimAt == default ? DateTime.UtcNow : remote.Walk.ClaimAt;
            if(carried) lead = late.Of(owner, lead, .5f + .15f * Math.Clamp(carrying.CarriedSlot, 0, 3));
            ShowLeader(lead, self.Position, carried);
            var behind = Flat(lead.Spot, self.Position);
            if(behind > 3) catchingUp = true; else if(behind < 1.5f) catchingUp = false;
            pace = catchingUp ? WalkPace.Run : WalkPace.Walk;
            Go(Trail(lead, self.Position), Facing(lead, self.Rotation, carried));
            if(lead.Jumping && !jumped) walker.Jump();
            jumped = lead.Jumping;
            walker.StuckJump(self.Position);
            return;
        }
        End();
        if(!slow && seat() is { } place) { pace = WalkPace.Walk; Go(place, faces()); return; }
        Go(null, float.NaN);

        void Go(Vector3? to, float facing) => walker.SetOrder(new(to, facing, pace, owner != 0 ? since : null, carried, locked));
    }

    /// <summary>(Carried) whether they can walk you: too far off, or you're mounted, and after a moment your keys are yours again.</summary>
    private bool Walked() {
        var stuck = false;
        if(owner == 0 && SelfActor() is { } self) {
            var leads = pairs.For(carrying.CarriedBy) is { Walk.Lead: not null };
            // (they say nothing of where to: as long as they only stand there. Gone on without you, you'd stand there for good)
            stuck = SelfRiding() || leads || !Apart(self.Position, out var far) || far > 6;
        }
        if(!stuck) notWalkedSince = default; else if(notWalkedSince == default) notWalkedSince = DateTime.UtcNow;
        return !stuck || (DateTime.UtcNow - notWalkedSince).TotalSeconds < 2;
    }

    private unsafe bool Apart(Vector3 me, out float far) {
        var by = ObjectAt(carrying.CarriedBy);
        far = by == null ? 0 : Vector3.Distance(me, by->Position);
        return by != null;
    }

    private RemotePlayer? Leader(IGameObject self) {
        if(carrying.CarriedBy != 0) return pairs.For(carrying.CarriedBy) is { Walk.Lead: { } there } by && Vector3.Distance(self.Position, there.Spot) <= 20 ? by : null;
        foreach(var remote in pairs.All) {
            if(remote.Walk.Lead is not { } lead || remote.Owner == 0) continue;
            var joined = held.With.Exists(w => w.Remote == remote);
            if(joined) remote.Walk.JoinedAt = DateTime.UtcNow;
            // (calling you over; or a hand changed over just now: the walk goes on through it)
            var calling = lead.Calling && held.Agreed(remote, Presence.MyIdent());
            if(!joined && !calling && (owner != remote.Owner || (DateTime.UtcNow - remote.Walk.JoinedAt).TotalSeconds > 1.5)) continue;
            if(!calling && leading.ILead(remote)) continue;
            if(Vector3.Distance(self.Position, lead.Spot) > 20 || Root(remote.Owner, out var at, out _, out _) && Vector3.Distance(at, lead.Spot) > 14) continue;
            return remote;
        }
        return null;
    }

    private float Facing(LeadInfo lead, float mine, bool carried) {
        if(float.IsNaN(lead.Facing)) { turnOffset = null; return float.NaN; }
        // (turning on the spot: you with them, by as much)
        if(lead.Turning && !lead.Moving && !carried) return WrapPi(lead.Facing + (turnOffset ??= WrapPi(mine - lead.Facing)));
        turnOffset = null;
        return WrapPi(lead.Facing + (lead.FaceToFace && !carried ? MathF.PI : 0));
    }

    /// <summary>Through the spots they wanted you at one after the other, so that no corner's cut.</summary>
    private Vector3 Trail(LeadInfo lead, Vector3 me) {
        if(lead.At != trailAt) {
            trailAt = lead.At;
            if(trail.Count == 0 || Flat(trail[^1], lead.Spot) > .3f) trail.Add(lead.Spot);
            if(trail.Count > 60) trail.RemoveAt(0);
        }
        for(var i = trail.Count - 1; i >= 0; i--) if(Flat(trail[i], me) < .6f) { trail.RemoveRange(0, i + 1); break; }
        if(trail.Count > 1) return trail[0];
        // (a little ahead, as they go: what's heard is a moment old. Nothing new for a while: they stand)
        return (DateTime.UtcNow - lead.At).TotalSeconds < .5 ? lead.Spot + new Vector3(lead.Velocity.X, 0, lead.Velocity.Y) * .2f : lead.Spot;
    }

    private static float Flat(Vector3 a, Vector3 b) => Horizontal(a - b).Length();

    // ---- whoever leads you, drawn where they see themselves beside you
    private DrawOffset offset = new();
    private Vector3 wanted, leaderLast, meLast;

    private unsafe void ShowLeader(LeadInfo lead, Vector3 me, bool carried) {
        var obj = ObjectAt(owner);
        if(obj == null || float.IsNaN(lead.Leader.X)) return;
        var real = (Vector3)obj->Position;
        Vector3 realStep = Horizontal(real - leaderLast), meStep = Horizontal(me - meLast);
        (leaderLast, meLast) = (real, me);
        if(realStep.Length() > .6f) realStep = default;
        if(meStep.Length() > .6f) meStep = default;
        // (seen in the next frame: where you both will be by then)
        var to = me + meStep + (lead.Leader - lead.Spot) - (real + realStep);
        if(to.Length() > (carried ? 15 : 3)) to = default;
        wanted = Vector3.Lerp(wanted, to, 1 - MathF.Exp(-Math.Clamp(lastDt, .001f, .1f) * 25));
        if(!float.IsNaN(lead.Facing)) obj->SetRotation(lead.Facing);
        if(Root(owner, out var drawn, out _, out _)) offset.Learn(Horizontal(drawn - real), realStep.Length());
        offset.Write(obj, wanted, obj->Rotation);
    }

    /// <summary>(You lead now) how far off where they stand they're drawn: let go of here.</summary>
    internal Vector3 GiveUp(nint who) {
        if(who == 0) return default;
        // (a key of yours ended it a moment ago, before this was asked)
        if(who == left.Who && clock.Elapsed.TotalSeconds - left.At < .1) { var from = left.Off; left = default; return from; }
        if(who != owner) return default;
        var was = wanted;
        End();
        left = default;
        return was;
    }

    private (nint Who, Vector3 Off, double At) left;
    internal unsafe void End() {
        if(owner == 0) return;
        left = (owner, wanted, clock.Elapsed.TotalSeconds);
        var obj = ObjectAt(owner);
        if(obj != null) obj->SetDrawOffset(0, 0, 0);
        (owner, since, wanted, turnOffset, catchingUp, jumped) = (0, default, default, null, false, false);
        offset = new();
        trail.Clear();
    }

    internal void Stop() { End(); walker.Stop(); }

    /// <summary>(Carried) what they said a moment ago, in place of what they say now: you come along a little later.</summary>
    private sealed class Late {
        private readonly Queue<(double Due, LeadInfo Lead)> waiting = new();
        private LeadInfo? latest;
        private DateTime seen;
        private nint whose;
        private double askedAt;
        internal LeadInfo Of(nint owner, LeadInfo lead, float by) {
            var now = clock.Elapsed.TotalSeconds;
            if(now - askedAt > .3 || owner != whose || latest == null || Vector3.Distance(latest.Spot, lead.Spot) > 15) { waiting.Clear(); (whose, latest, seen) = (owner, lead, lead.At); }
            askedAt = now;
            if(lead.At != seen) { seen = lead.At; waiting.Enqueue((now + by, lead)); }
            while(waiting.Count > 0 && waiting.Peek().Due <= now) latest = waiting.Dequeue().Lead;
            return latest;
        }
    }
}
