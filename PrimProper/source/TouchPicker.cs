using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;

namespace GrabbySlappy;

/// <summary>The mouse on somebody with the grab key held: a click slaps, held down the hand stays there, slides along with the mouse, or pulls the tail it has.</summary>
internal sealed class TouchPicker(Settings config, PeopleHands touches, PropDoings propDoings, HandModes handModes, SkinNow skinNow, Func<nint, bool> mayTouch, Func<float> uiScale) {
    private readonly record struct Pick(nint On, uint Is, SkinCloud Cloud, int Vertex, Vector3 At, bool Never, bool Refused);
    private sealed class Press { public Pick On; public double At; public Vector2 Mouse, Last; public bool Grabs, There, Walked; public double Tried; public float Deep; }

    private const float Reach = 4.2f;                     // (metres from you: nobody further off is looked at)
    private const int LookEvery = 40;                     // (ms)
    private readonly Press?[] presses = new Press?[2];
    private readonly Press?[] late = new Press?[2];       // (slaps clicked before all there is to know for them was: as soon as it is)
    private Pick? seen;
    private Vector2 seenFor;
    private long seenAt;
    private string says = string.Empty;
    private long saidAt;

    internal bool Pressing => presses[0] != null || presses[1] != null;

    private void Say(string what) => (says, saidAt) = (what, Environment.TickCount64);

    /// <summary>The grab key let go of: whatever isn't locked goes.</summary>
    internal void End() {
        for(var side = 0; side < 2; side++) Release(side);
        seen = null;
        late[0] = late[1] = null;
    }

    /// <summary>Nothing's looked at or pressed any more.</summary>
    internal void Drop() => (presses[0], presses[1], late[0], late[1], seen) = (null, null, null, null, null);

    /// <summary>(Still them: not somebody else who's in their place in memory now.)</summary>
    private static bool There(in Pick on) => Presence.Has(on.On) && Presence.Number(on.On) == on.Is;

    private void Release(int side) {
        if(presses[side] is not { } press) return;
        presses[side] = null;
        if(press.Grabs && (!handModes.Locked || touches.Of(SelfActor()?.Address ?? 0, side) is { Hover: true })) touches.LetGo(side);
    }

    /// <param name="over">The mouse is on the world, not on a window.</param>
    /// <returns>The mouse is on somebody, or has hold of them: nothing else is to be done with it.</returns>
    internal bool Update(Vector2 mouse, double now, bool over, Grabbing grabbing, ImDrawListPtr draw) {
        if(SelfActor() is not { } me || !config.TouchPeople) { End(); return false; }
        for(var side = 0; side < 2; side++) {
            if(presses[side] is { } press) Held(me.Address, side, press, mouse, now, grabbing);
            if(late[side] is { } slap) { late[side] = null; if(now - slap.At < .8) Slap(me.Address, side, slap); }
        }
        if(over && !Pressing || over && (grabbing.HandClicked(0) || grabbing.HandClicked(1))) Look(me.Address, mouse);
        else if(!Pressing) seen = null;
        if(over && seen is { } on)
            for(var side = 0; side < 2; side++) {
                if(!grabbing.HandClicked(side) || presses[side] != null) continue;
                if(on.Refused) { Say("They've turned Touch off for you."); continue; }
                if(on.On == me.Address && TouchSpots.ArmOf(on.Cloud, on.Cloud.Vertices[on.Vertex], side)) continue;   // (nor the arm that's to do it)
                if(!Free(me.Address, side)) { Say($"Your {(side == 0 ? "left" : "right")} hand is full."); continue; }
                presses[side] = new Press { On = on, At = now, Mouse = mouse, Last = mouse, Deep = CameraPosition(out var eye) ? Vector3.Distance(eye, on.At) : 1 };
            }
        if(Environment.TickCount64 - saidAt < 1600) PluginTip.Text(says);
        else if(seen is { } there && !Pressing) Mark(there, draw);
        return Pressing || seen != null;
    }

    // (one that's on somebody already is taken from there; one on a table comes off it)
    private bool Free(nint me, int side) => !touches.InHand(me, side) && !touches.Taken(me, side) && (touches.Holds(me, side) || propDoings.FreeHand(me, side));

    private void Held(nint me, int side, Press press, Vector2 mouse, double now, Grabbing grabbing) {
        var down = grabbing.HandDown(side);
        if(!There(press.On)) { Release(side); return; }
        if(!press.Grabs) {
            if(!down) { presses[side] = null; if(!press.On.Never) Slap(me, side, press); return; }
            if(now - press.At <= config.ClickTime && Vector2.Distance(mouse, press.Mouse) <= 8 * uiScale()) return;
            press.Grabs = true;
        }
        if(!down) { Release(side); return; }
        if(!press.There) { if(now - press.Tried > .06) { press.Tried = now; Take(me, side, press); } return; }
        if(!touches.Holds(me, side)) { presses[side] = null; return; }
        if(Vector2.DistanceSquared(mouse, press.Last) < .5f || now - press.Tried < .05) return;
        (press.Last, press.Tried) = (mouse, now);
        if(touches.Of(me, side) is { IsTail: true } tail) { Pull(tail, press, mouse); return; }
        // (along them. Where no hand goes: over it, clear of them)
        if(PickOn(press.On.On, me, mouse) is { } next && !(touches.Of(me, side) is { } lies && lies.On == next.On && lies.Cloud == next.Cloud && lies.Vertex == next.Vertex) && !(next.On == me && TouchSpots.ArmOf(next.Cloud, next.Cloud.Vertices[next.Vertex], side)) && (next.Never || TouchSpots.ZoneOf(next.Cloud.Vertices[next.Vertex]) != TouchSpots.Tail))
            touches.Put(me, side, next.On, next.Cloud, next.Vertex, TouchSpots.ZoneOf(next.Cloud.Vertices[next.Vertex]), false, hover: next.Never);
    }

    private void Take(nint me, int side, Press press) {
        var on = press.On;
        var gap = touches.Put(me, side, on.On, on.Cloud, on.Vertex, TouchSpots.ZoneOf(on.Cloud.Vertices[on.Vertex]), false, hover: on.Never);
        if(gap is not { } lacks) return;                   // (not known yet: again in a moment)
        if(lacks == 0) { press.There = true; return; }
        if(press.Walked) return;
        // (a step nearer first, as to a table)
        press.Walked = true;
        if(lacks > 1.2f || on.On == me) { Say(on.On == me ? "Your hand doesn't get there." : "Too far away. Step closer."); presses[side] = null; return; }
        propDoings.RpUpTo(on.At, side, () => { }, on.At);
    }

    private void Slap(nint me, int side, Press press) {
        var on = press.On;
        if(!There(on)) return;
        var zone = TouchSpots.ZoneOf(on.Cloud.Vertices[on.Vertex]);
        var gap = touches.Put(me, side, on.On, on.Cloud, on.Vertex, zone, true);
        if(gap == null) { late[side] = press; return; }
        if(gap is not (> 0 and var lacks)) return;
        if(lacks > 1.2f || on.On == me) { Say(on.On == me ? "Your hand doesn't get there." : "Too far away. Step closer."); return; }
        propDoings.RpUpTo(on.At, side, () => { if(There(on) && !touches.Refused(on.On) && touches.Put(me, side, on.On, on.Cloud, on.Vertex, zone, true) is > 0) Say("Too far away. Step closer."); }, on.At);
    }

    /// <summary>The tail goes with the mouse, as far off as it was taken hold of.</summary>
    private static void Pull(BodyTouch tail, Press press, Vector2 mouse) {
        if(!LeanPicker.MouseRay(mouse, out var eye, out var way) || !Root(tail.On, out var at, out var turn, out var scale)) return;
        tail.Pulled = Vector3.Transform(eye + Vector3.Normalize(way) * press.Deep - at, Quaternion.Inverse(turn)) / scale;
    }

    // ---------------------------------------------------------------- what's under the mouse

    private void Look(nint me, Vector2 mouse) {
        var now = Environment.TickCount64;
        if(now - seenAt < LookEvery && Vector2.DistanceSquared(mouse, seenFor) < 1) return;
        if(now - seenAt < LookEvery / 2) return;
        (seenAt, seenFor, seen) = (now, mouse, null);
        if(!Root(me, out var rootAt, out _, out _)) return;
        Pick? best = null;
        var nearest = float.MaxValue;
        if(!CameraPosition(out var eye)) return;
        var gpose = Moment.GPosing;
        foreach(var obj in Objects) {
            if(obj is not ICharacter || obj.Address == 0 || gpose && obj.ObjectIndex < 200 || Vector3.DistanceSquared(obj.Position, rootAt) > Reach * Reach) continue;
            if(obj.Address != me && obj.ObjectKind == ObjectKind.Pc && !gpose && !mayTouch(obj.Address)) continue;
            if(PickOn(obj.Address, me, mouse) is not { } pick || Vector3.Distance(eye, pick.At) is var far && far >= nearest) continue;
            (best, nearest) = (pick, far);
        }
        seen = best;
    }

    /// <summary>The skin of that one under the mouse: the nearest to the camera of what's right there.</summary>
    private Pick? PickOn(nint who, nint me, Vector2 mouse) {
        return LeanPicker.MouseRay(mouse, out var eye, out var way) ? PickAlong(who, me, eye, Vector3.Normalize(way)) : null;
    }
    private unsafe Pick? PickAlong(nint who, nint me, Vector3 eye, Vector3 way) {
        if(!Root(who, out var rootAt, out var rootTurn, out var rootScale)) return null;
        // (the line's nowhere near them)
        var size = MathF.Max(rootScale.Y, .05f);
        if(Vector3.Distance(eye + way * MathF.Max(0, Vector3.Dot(rootAt + Vector3.UnitY * size - eye, way)), rootAt + Vector3.UnitY * size) > 1.5f * size) return null;
        RequestSkin(who, ghostHand: who == me);
        if(Skin(who) is not { } cloud) return null;
        var pose = Pose(who, out _);
        if(pose == null) return null;
        var body = BodyFor(who);
        // (all of it in their own space: a point's worked out in that)
        var undo = Quaternion.Inverse(rootTurn);
        Vector3 from = Vector3.Transform(eye - rootAt, undo) / rootScale, along = Vector3.Normalize(Vector3.Transform(way, undo) / rootScale);
        const float Wide = .034f;
        var (front, hit, off) = (float.MaxValue, -1, 0f);
        under.Clear();
        cloud.Blocks.Along(skinNow, body, pose, cloud, from, along, Wide, near);
        foreach(var block in near) {
            foreach(var i in cloud.Blocks.All[block].Points) {
                var v = cloud.Vertices[i];
                if(!skinNow.SkinPointNow(body, pose, cloud, v, out var at, out var normal)) continue;
                var deep = Vector3.Dot(at - from, along);
                if(deep <= .05f || Vector3.DistanceSquared(from + along * deep, at) is var far && far > Wide * Wide || Vector3.Dot(normal, along) > .25f) continue;
                under.Add((v.Index, deep, far));
                front = MathF.Min(front, deep);
            }
        }
        if(under.Count == 0) return null;
        off = float.MaxValue;
        foreach(var (index, deep, far) in under) if(deep < front + .05f && (far < off || far == off && index < hit)) (hit, off) = (index, far);
        if(hit < 0 || !skinNow.SkinPointNow(body, pose, cloud, cloud.Vertices[hit], out var spot, out _)) return null;
        var vertex = cloud.Vertices[hit];
        return new Pick(who, Presence.Number(who), cloud, hit, rootAt + Vector3.Transform(spot * rootScale, rootTurn), TouchSpots.OffLimits(cloud, vertex),
            who != me && touches.Refused(who));
    }
    private readonly List<(int Index, float Deep, float Far)> under = new();
    private readonly List<int> near = new();

    private void Mark(Pick on, ImDrawListPtr draw) {
        if(!GameGui.WorldToScreen(on.At, out var at)) return;
        if(on.Never || on.Refused) {
            draw.AddCircle(at, 7 * uiScale(), ImGui.GetColorU32(new Vector4(.75f, .75f, .75f, .55f)), 24, 1.5f * uiScale());
            if(on.Refused) PluginTip.Text("They've turned Touch off for you.");
            else PluginTip.Show(string.Empty, null, ("Hover", "Hold"));
            return;
        }
        draw.AddCircle(at, 9 * uiScale(), ImGui.GetColorU32(GrabbySlappy.Look.Accent), 32, 2 * uiScale());
        PluginTip.Show(TouchSpots.ZoneOf(on.Cloud.Vertices[on.Vertex]) == TouchSpots.Tail ? "Tail" : string.Empty, null, ("Slap", "Click"), ("Grab", "Hold"));
    }
}
