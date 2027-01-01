using System;
using System.Collections.Generic;
using System.Numerics;

namespace GrabbySlappy;

/// <summary>Drool with an idle face: a thread off the lower lip that stretches, thins and lets a drop go. Only ever off the lip, with the tongue
/// in (FaceMood.DroolWanted). Drawn with what's poured (PropPours.cs): the same clear stuff. The motion's the original's.</summary>
internal sealed class Drool(Faces faces, PropEffects effects) {
    private const int Points = 8, Drops = 4;
    private const float Within = 4f, KeptWithin = 4.5f;   // (metres from the camera: begun, and kept - or it'd flicker at the edge)
    private const float Thread = .0020f;                  // (half as thick as it is at the lip)

    /// <summary>One length of it, or (Low as Up) a drop. Radii in metres.</summary>
    internal readonly record struct Bit(Vector3 Up, Vector3 Low, float UpR, float LowR);

    private struct Drop { public bool On; public Vector3 At, Speed; public float Size; public double Since; }

    /// <summary>One mouth's.</summary>
    internal sealed class Run {
        private readonly Vector3[] offsets = new Vector3[Points], bend = new Vector3[Points], rate = new Vector3[Points];
        private readonly Drop[] drops = new Drop[Drops];
        private bool on;
        private float segment, mass, snapAt, pinch, lifetime;
        private double started, brokeAt = -1, next, time = double.NaN;
        private Vector3 anchor, stepped, velocity;

        /// <summary>None of it left.</summary>
        internal bool Done => !on && !Array.Exists(drops, d => d.On);

        /// <summary>On to now: the lip's there.</summary>
        internal void Step(double now, Vector3 lip, float floor, float size, bool stopping, Random chance) {
            const double step = 1.0 / 120;
            if(double.IsNaN(time) || now - time > .12 || now < time || Vector3.DistanceSquared(lip, anchor) > .25f * size * size) {
                // (just begun; a redraw, a teleport: no thread across the room)
                on = false;
                (anchor, stepped, velocity, time, next) = (lip, lip, default, now, now + .3);
                return;
            }
            var (from, since) = (anchor, time);
            while(time + step <= now) {
                time += step;
                anchor = Vector3.Lerp(from, lip, (float)Math.Clamp((time - since) / (now - since), 0, 1));
                Tick((float)step, floor, size, stopping, chance);
            }
            anchor = lip;
        }

        private void Tick(float dt, float floor, float size, bool stopping, Random chance) {
            var load = Load(size, dt);
            if(!on && !stopping && time >= next) {
                on = true;
                (started, brokeAt, pinch) = (time, -1, 0);
                lifetime = 4.3f + 1.4f * chance.NextSingle();
                snapAt = (.034f + .022f * chance.NextSingle()) * size;
                Array.Clear(offsets); Array.Clear(bend); Array.Clear(rate);
            }
            for(var i = 0; i < Drops; i++) {
                ref var d = ref drops[i];
                if(!d.On) continue;
                d.Speed.Y -= 9.81f * dt;
                d.At += d.Speed * dt;
                if(d.At.Y <= floor || time - d.Since > 3) d.On = false;
            }
            if(!on) return;
            if(brokeAt >= 0) {
                if(time - brokeAt >= .23) { on = false; return; }
                segment *= .87f;
            } else Stretch((float)(time - started), size);
            if(stopping) pinch = MathF.Max(pinch, Math.Clamp((float)(time - started), 0, 1));
            var end = offsets[^1];
            Bend(load, MathF.Max(0, anchor.Y - floor - .001f), dt);
            if(brokeAt >= 0 || pinch < 1) return;
            brokeAt = time;
            next = time + .6 + 1.2 * chance.NextDouble();
            var speed = velocity * .35f + (offsets[^1] - end) / dt;
            if(speed.LengthSquared() > .36f * size * size) speed = Vector3.Normalize(speed) * (.6f * size);
            var free = Array.FindIndex(drops, d => !d.On);
            if(free >= 0) drops[free] = new() { On = true, At = anchor + offsets[^1], Speed = speed, Size = Bead * size, Since = time };
        }

        private void Stretch(float elapsed, float size) {
            var age = Math.Clamp(elapsed / lifetime, 0f, 1f);
            var t = Math.Clamp((age - .025f) / .975f, 0f, 1f);
            var far = .74f * (1f - (1f - t) * (1f - t) * (1f - t)) + .26f * t * t * t * t;
            var least = .00105f * size;
            segment = (least + (snapAt - least) * far) / (Points - 1);
            mass = MathF.Min(1f, .04f + 2.4f * age);
            pinch = MathF.Max(0f, 1f - (1f - age) / .08f);
        }

        // (how the head's moving pulls at it: eased, and never by much)
        private Vector3 Load(float size, float dt) {
            var moving = (anchor - stepped) / dt;
            stepped = anchor;
            var most = 1.5f * size;
            if(moving.LengthSquared() > most * most) moving = Vector3.Normalize(moving) * most;
            var change = (moving - velocity) * (1f - MathF.Exp(-dt * 24f));
            velocity += change;
            var load = (change / dt + 1.5f * velocity) / (9.81f * size);
            var side = new Vector3(load.X, 0, load.Z);
            var to = -.32f * side / MathF.Sqrt(.64f + side.LengthSquared());
            to.Y = .045f * MathF.Tanh(load.Y);
            return to;
        }

        // (the heavy end's later to follow)
        private void Bend(Vector3 load, float clear, float dt) {
            for(var i = 1; i < Points; i++) {
                var t = i / (Points - 1f);
                var quick = 32f - 15f * t * mass;
                var to = brokeAt >= 0 ? Vector3.Zero : load * (.52f + .48f * t);
                rate[i] += ((to - bend[i]) * quick * quick - 1.65f * quick * rate[i]) * dt;
                var b = bend[i] += rate[i] * dt;
                var at = offsets[i - 1] + Vector3.Normalize(new Vector3(b.X, -1, b.Z)) * (segment * (1f + b.Y));
                at.Y = MathF.Max(at.Y, -clear);
                offsets[i] = at;
            }
        }

        private const float Bead = .0036f;
        // (broad at the lip, thinning on the way down, a neck just over the bead)
        private float Radius(int k, float size) {
            var grown = Math.Clamp((float)(time - started) / .32f, .06f, 1f);
            var back = brokeAt < 0 ? 0f : Math.Clamp((float)(time - brokeAt) / .23f, 0, 1);
            var thin = Thread * (1.05f - .55f * Math.Clamp(segment * (Points - 1) / snapAt, 0, 1));
            var r = k switch {
                0 => Thread * 1.15f,
                Points - 2 => thin * (1f - .85f * pinch),
                Points - 1 => brokeAt >= 0 ? thin * .3f : Bead * (.45f + .55f * MathF.Cbrt(mass)),
                _ => thin
            };
            return MathF.Max(.0001f, r * size * grown * (1 - back * back));
        }

        internal void Show(List<Bit> into, float size) {
            if(on) {
                for(var i = 1; i < Points; i++) {
                    if(Vector3.DistanceSquared(offsets[i], offsets[i - 1]) < 1e-10f) continue;
                    into.Add(new(anchor + offsets[i - 1], anchor + offsets[i], Radius(i - 1, size), i == Points - 1 ? Radius(Points - 2, size) : Radius(i, size)));
                }
                if(brokeAt < 0) into.Add(new(anchor + offsets[^1], anchor + offsets[^1], Radius(Points - 1, size), 0));
            }
            foreach(var d in drops) if(d.On) into.Add(new(d.At, d.At, d.Size, 0));
        }
    }

    private readonly Dictionary<nint, Run> runs = ByAddress.Map<Run>();
    private readonly Random chance = new();
    private bool shown;

    /// <summary>Somebody's at it, or has been a moment ago.</summary>
    internal bool Any => runs.Count > 0 || shown || faces.Drools;

    /// <summary>(The bone update, after the faces) everybody's a frame on, and shown.</summary>
    internal void Step() {
        var bits = effects.Drips;
        if(!Any) return;
        bits.Clear();
        var now = clock.Elapsed.TotalSeconds;
        using var lent = Spare.List(out List<nint> who);
        faces.Drooling(who);
        foreach(var one in who) if(!runs.ContainsKey(one) && Seen(one, Within)) runs[one] = new Run();
        using var lentGone = Spare.List(out List<nint> gone);
        foreach(var (one, run) in runs) {
            var stopping = !who.Contains(one);
            if(!Presence.Has(one) || stopping && run.Done || !Seen(one, KeptWithin) || !Lip(one, out var lip) || !Root(one, out var root, out _, out var scale)) { gone.Add(one); continue; }
            var size = Math.Clamp(scale.Y, .3f, 3f);
            run.Step(now, lip, root.Y, size, stopping, chance);
            run.Show(bits, size);
        }
        foreach(var one in gone) runs.Remove(one);
        if(bits.Count > 0 || shown) effects.ShowDrips();
        shown = bits.Count > 0;
    }

    internal void Clear() {
        runs.Clear();
        effects.Drips.Clear();
        if(shown) effects.ShowDrips();
        shown = false;
    }

    /// <summary>Close by and on the screen: and never yours in first person (the camera's in your head).</summary>
    private static bool Seen(nint who, float within) {
        if(!Moment.GPosing && SelfActor()?.Address == who && GameCamera.FirstPerson()) return false;
        if(!Root(who, out var at, out _, out var size) || !CameraPosition(out var camera)) return false;
        return Vector3.Distance(camera, at + Vector3.UnitY * (1.3f * Math.Clamp(size.Y, .3f, 3f))) <= within && !OffScreen(who);
    }

    /// <summary>The lower lip, a little to their left, where it'd run over first.</summary>
    private unsafe bool Lip(nint who, out Vector3 at) {
        at = default;
        var pose = FacePose(who, alternateJaw: true);
        if(pose == null || pose->Skeleton == null || !Root(who, out var origin, out var turn, out var scale)) return false;
        var names = FaceBoneIndex(pose);
        bool Point(string name, out Vector3 point) {
            point = default;
            if(!names.TryGetValue(name, out var i) || !PeekModel(pose, i, out var bone)) return false;
            point = ToVector(bone.Translation);
            return float.IsFinite(point.LengthSquared());
        }
        if(!Point("j_f_dlip_02_l", out var left)) return false;
        var outer = Point("j_f_dmlip_02_l", out var l) ? l : left;
        var corner = Point("j_f_dslip_l", out var c) ? c : outer;
        var forward = Point("j_f_bero_02", out var middle) && Point(TongueEnd, out var end) && Vector3.DistanceSquared(end, middle) > 1e-8f ? Vector3.Normalize(end - middle) : Vector3.UnitZ;
        var lip = Vector3.Lerp(Vector3.Lerp(left, outer, .42f), Vector3.Lerp(outer, corner, .48f), .44f) + .002f * forward;
        // (the head as drawn: Customize+ may have moved it after we posed it)
        at = origin + Vector3.Transform(Vector3.Transform(lip, faces.HeadShift(who)) * scale, turn);
        return float.IsFinite(at.LengthSquared());
    }
}
