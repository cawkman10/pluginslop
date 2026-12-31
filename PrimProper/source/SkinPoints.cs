using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.Havok.Animation.Rig;
using PickState = GrabbySlappy.SkinCloud.PickState;

namespace GrabbySlappy;

// The skin's points (SkinLibrary) as they are now: moved with their bones, drawn as dots to see whether they sit on the
// real skin, kept out of by the hands and picked by the mouse.
internal static partial class SkinPoints {
    /// <summary>A bone's current transform (model space), as posed now (springs included).</summary>
    internal static unsafe bool CurrentTransform(nint actor, Body body, string name, out Vector3 at, out Quaternion turn, out Vector3 scale) {
        at = default; turn = Quaternion.Identity; scale = Vector3.One;
        var pose = Pose(actor, out _);
        if(pose == null) return false;
        var index = BoneIndex(body, pose, name);
        // (not in the body's skeleton: the ears' / tail's, in the others)
        if(index < 0 && (!CachedAnyBone(actor, name, out pose, out index) || pose == null)) return false;
        // (just read - not "synced": asking the game to sync the skeleton here, from the UI, can change what the
        // bone update and Customize+ see next)
        if(!PeekModel(pose, index, out var t)) return false;
        at = ToVector(t.Translation);
        turn = new Quaternion(t.Rotation.X, t.Rotation.Y, t.Rotation.Z, t.Rotation.W);
        scale = ToVector(t.Scale);
        return float.IsFinite(at.X) && float.IsFinite(turn.W);
    }

    /// <summary>Where a character's skin points are now (model space): each moved by all its bones, by their weights -
    /// the way the game skins the mesh.</summary>
    internal static bool SkinPointsNow(nint actor, SkinCloud cloud, List<(Vector3 Model, Vector3 Normal, ZoneKind Kind)> output, ZoneKind? only = null, ZoneKind? also = null,
        List<SkinVertex>? which = null, Func<SkinVertex, bool>? keep = null) {
        output.Clear();
        which?.Clear();
        var body = BodyFor(actor);
        var count = cloud.BoneNames.Count;
        var ok = new bool[count];
        var curAt = new Vector3[count];
        var curTurn = new Quaternion[count];
        var grow = new Vector3[count];
        var restAt = new Vector3[count];
        var restUndo = new Quaternion[count];
        var spin = new Quaternion[count];
        for(var b = 0; b < count; b++) {
            var name = cloud.BoneNames[b];
            if(!cloud.Rest.TryGetValue(name, out var rest) || !CurrentTransform(actor, body, name, out var at, out var turn, out var scale)) continue;
            ok[b] = true;
            curAt[b] = at; curTurn[b] = turn;
            grow[b] = new Vector3(scale.X / MathF.Max(rest.Scale.X, 1e-4f), scale.Y / MathF.Max(rest.Scale.Y, 1e-4f), scale.Z / MathF.Max(rest.Scale.Z, 1e-4f));
            restAt[b] = rest.At; restUndo[b] = Quaternion.Inverse(rest.Turn);
            spin[b] = Quaternion.Normalize(turn * restUndo[b]);
        }
        foreach(var v in cloud.Vertices) {
            if(only != null && v.Kind != only && v.Kind != also) continue;
            if(keep != null && !keep(v)) continue;
            var sum = Vector3.Zero;
            var facing = Vector3.Zero;
            var total = 0f;
            for(var k = 0; k < v.Bones.Length; k++) {
                var b = v.Bones[k];
                if(!ok[b]) continue;
                // rest pose -> that bone's own space -> where the bone is now
                var local = Vector3.Transform(v.Rest - restAt[b], restUndo[b]);
                sum += (curAt[b] + Vector3.Transform(local * grow[b], curTurn[b])) * v.Weights[k];
                facing += Vector3.Transform(v.RestNormal, spin[b]) * v.Weights[k];
                total += v.Weights[k];
            }
            if(total <= 0.01f) continue;
            output.Add((sum / total, facing.LengthSquared() > 1e-8f ? Vector3.Normalize(facing) : Vector3.Zero, v.Kind));
            which?.Add(v);
        }
        return output.Count > 0;
    }
}

/// <summary>Draws a diagnostic dot overlay of sampled skin and hand vertices near active holds and the hovered body spot.</summary>
internal sealed class SkinDots(Holds holds, GrabMesh grabMesh, SkinNow skinNow) {
    internal bool ShowSkin { get; private set; }
    internal string SkinNote { get; private set; } = string.Empty;

    private readonly List<(Vector3 Model, Vector3 Normal, ZoneKind Kind)> skinScratch = new();

    /// <summary>Test view: the skin points round where your hands hold and where the mouse points, as dots over the game
    /// (only there - all of them, every frame, was a big slowdown).</summary>
    internal unsafe void DrawSkin(HandOverlay handOverlay) {
        if(!ShowSkin) return;
        var self = SelfActor();
        if(self == null) return;
        var draw = ImGui.GetForegroundDrawList();
        uint butt = ImGui.GetColorU32(new Vector4(1f, 0.45f, 0.75f, 0.9f)), breasts = ImGui.GetColorU32(new Vector4(0.4f, 0.9f, 1f, 0.9f));
        uint penis = ImGui.GetColorU32(new Vector4(1f, 0.85f, 0.3f, 0.9f)), thighs = ImGui.GetColorU32(new Vector4(0.5f, 1f, 0.5f, 0.6f));
        uint torso = ImGui.GetColorU32(new Vector4(0.8f, 0.8f, 0.8f, 0.35f));
        uint loose = ImGui.GetColorU32(new Vector4(1f, 0.6f, 0.2f, 0.9f));   // ears, tail
        // your hands that hold something (white): where the bone update left their skin (already worked out there)
        var white = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.85f));
        for(var side = 0; side < 2; side++)
            if(handOverlay.At(side) is { Valid: true, DrawnHand: { } drawnHand })
                foreach(var world in drawnHand) if(GameGui.WorldToScreen(world, out var held)) draw.AddCircleFilled(held, 1.4f, white);
        // where to show the skin: round each hand's spot, and round the spot under the mouse - that part's skin
        var focus = new List<(nint Actor, ZoneKind Kind, Vector3 World)>();
        foreach(var hold in holds.ActingNow.Hands)
            if(hold is { Releasing: false } && ZoneDef.All[hold.Zone].Kind != ZoneKind.Hand) focus.Add((hold.Actor, ZoneDef.All[hold.Zone].Kind, hold.Part.SurfaceWorld));
        if(grabMesh.PickedWithin(300) is { } pick && Skin(pick.Actor) is { } pickCloud &&
            pick.Vertex >= 0 && pick.Vertex < pickCloud.Vertices.Count) {
            var pickPose = Pose(pick.Actor, out _);
            if(pickPose != null && Root(pick.Actor, out var pickRoot, out var pickTurn, out var pickScale) &&
                skinNow.SkinPointNow(BodyFor(pick.Actor), pickPose, pickCloud, pickCloud.Vertices[pick.Vertex], out var pickAt, out _))
                focus.Add((pick.Actor, pick.Kind, pickRoot + Vector3.Transform(pickAt * pickScale, pickTurn)));
        }
        var actors = new List<nint> { self.Address };
        foreach(var f in focus) if(!actors.Contains(f.Actor)) actors.Add(f.Actor);
        foreach(var actor in actors) {
            RequestSkin(actor);
            var cloud = Skin(actor);
            var note = cloud?.Note ?? "Reading the models...";
            if(actor == self.Address) SkinNote = note;
            else SkinNote += $"\n\nThe character in your hand:\n{note}";
            if(cloud == null || !Root(actor, out var rootAt, out var rootTurn, out var rootScale)) continue;
            // this one's spots, in its model space
            var spots = new List<(ZoneKind Kind, Vector3 Model)>();
            var undo = Quaternion.Inverse(rootTurn);
            var size = MathF.Max(rootScale.Y, 0.01f);
            foreach(var f in focus) if(f.Actor == actor) spots.Add((f.Kind, Vector3.Transform(f.World - rootAt, undo) / size));
            if(spots.Count == 0) continue;
            const float Show = 0.25f, RestNear = 0.8f;   // shown this near a spot (as posed now); a first sift by the rest pose (anywhere-on-the-body only)
            var lala = LalaGuard(actor);
            bool Keep(SkinVertex v) {
                if(lala && LalaOff(v.Kind)) return false;   // (a Lalafell's - or yours one: not these)
                foreach(var (kind, model) in spots) {
                    if(kind == ZoneKind.Skin || kind == ZoneKind.Body) { if(ZoneDef.Touchable(v.Kind) && Vector3.DistanceSquared(v.Rest, model) < RestNear * RestNear) return true; }
                    else if(v.Kind == kind || (kind == ZoneKind.Butt && v.Kind == ZoneKind.Thighs)) return true;
                }
                return false;
            }
            if(!SkinPointsNow(actor, cloud, skinScratch, keep: Keep)) continue;
            foreach(var (model, _, kind) in skinScratch) {
                var near = false;
                foreach(var spot in spots) if(Vector3.DistanceSquared(model, spot.Model) < Show * Show) { near = true; break; }
                if(!near) continue;
                var world = rootAt + Vector3.Transform(model * rootScale, rootTurn);
                if(GameGui.WorldToScreen(world, out var screen))
                    draw.AddCircleFilled(screen, kind is ZoneKind.Body or ZoneKind.Skin ? 1f : 1.6f, kind switch { ZoneKind.Butt => butt, ZoneKind.Breasts => breasts, ZoneKind.Thighs => thighs, ZoneKind.Body or ZoneKind.Skin => torso, ZoneKind.Ears or ZoneKind.Tail => loose, _ => penis });
            }
        }
    }
}

internal static partial class SkinPoints {

    /// <summary>As HandSkin - and which bone each point hangs off (its top one), into <paramref name="bones"/>.</summary>
    internal static unsafe void HandSkinOn(Body body, PoseView pose, nint self, int side, BoneSet onBones, List<Vector3> output, List<int> bones) {
        output.Clear();
        bones.Clear();
        if(Skin(self) is not { } cloud) return;
        var names = BoneNames(body, pose);
        foreach(var hp in cloud.Hand[side]) {
            hp.Slots(names, out var top);
            if(!onBones.Contains(top)) continue;
            if(!HandPointNow(body, pose, hp, out var at, out _)) continue;
            output.Add(at);
            bones.Add(top);
        }
    }

    internal static bool HasHandSkin(nint self, int side) => Skin(self) is { } cloud && cloud.Hand[side].Count > 20;
}

internal sealed unsafe partial class HandPoser {
    private readonly List<int> fingerSkinBones = new();
}

internal static partial class SkinLibrary {
    /// <summary>Every zone, with the soft-bone belly / thigh variants.</summary>
    internal static IEnumerable<ZoneDef> AllZoneVariants() {
        foreach(var zone in ZoneDef.All) yield return zone;
        foreach(var zone in ZoneDef.SoftThighs) yield return zone;
    }

    private const float PatchSize = 0.09f;   // (m: a patch is the skin following one bone within a cube this big, in that bone's space)

    /// <summary>A character's skin cut into patches (once per skin): each point's patch, each patch's middle and reach.</summary>
    internal static void MakePatches(SkinCloud cloud) {
        var count = cloud.BoneNames.Count;
        var index = new Dictionary<(int, int, int, int), int>();
        var sums = new List<Vector3>();
        var members = new List<int>();
        var bones = new List<int>();
        var locals = new Vector3[cloud.Vertices.Count];
        for(var n = 0; n < cloud.Vertices.Count; n++) {
            var v = cloud.Vertices[n];
            v.MainBone = -1;
            var main = 0;
            for(var k = 1; k < v.Weights.Length && k < v.Bones.Length; k++) if(v.Weights[k] > v.Weights[main]) main = k;
            if(v.Bones.Length == 0 || v.Bones[main] < 0 || v.Bones[main] >= count) continue;
            var bone = v.Bones[main];
            if(!cloud.Rest.TryGetValue(cloud.BoneNames[bone], out var rest)) continue;
            var local = Vector3.Transform(v.Rest - rest.At, Quaternion.Inverse(rest.Turn));
            if(!float.IsFinite(local.X + local.Y + local.Z)) continue;
            locals[n] = local;
            var key = (bone, (int)MathF.Floor(local.X / PatchSize), (int)MathF.Floor(local.Y / PatchSize), (int)MathF.Floor(local.Z / PatchSize));
            if(!index.TryGetValue(key, out var patch)) { index[key] = patch = sums.Count; sums.Add(Vector3.Zero); members.Add(0); bones.Add(bone); }
            sums[patch] += local;
            members[patch]++;
            v.MainBone = patch;
        }
        var patches = new (int Bone, Vector3 Local, float Radius)[sums.Count];
        for(var p = 0; p < patches.Length; p++) patches[p] = (bones[p], sums[p] / Math.Max(members[p], 1), 0f);
        for(var n = 0; n < cloud.Vertices.Count; n++) {
            var p = cloud.Vertices[n].MainBone;
            if(p < 0) continue;
            var far = Vector3.Distance(locals[n], patches[p].Local);
            if(far > patches[p].Radius) patches[p].Radius = far;
        }
        // each patch's points; each bone's patches, and a ball round all of that bone's skin
        var points = new List<int>[patches.Length];
        var loose = new List<int>();
        for(var n = 0; n < cloud.Vertices.Count; n++) {
            var p = cloud.Vertices[n].MainBone;
            if(p < 0) loose.Add(n); else (points[p] ??= new List<int>()).Add(n);
        }
        var ofBone = new List<int>[count];
        var middles = new Vector3[count];
        var weights = new int[count];
        for(var p = 0; p < patches.Length; p++) {
            (ofBone[patches[p].Bone] ??= new List<int>()).Add(p);
            middles[patches[p].Bone] += patches[p].Local * members[p];
            weights[patches[p].Bone] += members[p];
        }
        var balls = new (Vector3 Local, float Radius)[count];
        for(var b = 0; b < count; b++) {
            if(weights[b] == 0) continue;
            var middle = middles[b] / weights[b];
            var reach = 0f;
            foreach(var p in ofBone[b]) reach = MathF.Max(reach, Vector3.Distance(patches[p].Local, middle) + patches[p].Radius);
            balls[b] = (middle, reach);
        }
        cloud.PatchPoints = Array.ConvertAll(points, list => list?.ToArray() ?? Array.Empty<int>());
        cloud.LoosePoints = loose.ToArray();
        cloud.BonePatches = Array.ConvertAll(ofBone, list => list?.ToArray() ?? Array.Empty<int>());
        cloud.BoneBalls = balls;
        cloud.PatchBoxes = Array.ConvertAll(cloud.PatchPoints, list => PatchBox(cloud, list));
        cloud.Patches = patches;
    }

    /// <summary>A patch's skin a hand can rest on: the box it's in at rest, and every bone that moves any of it.</summary>
    internal static (Vector3 Middle, Vector3 Half, int[] Bones) PatchBox(SkinCloud cloud, int[] list) {
        Vector3 low = new(float.MaxValue), high = new(float.MinValue);
        var bones = new List<int>();
        foreach(var n in list) {
            var v = cloud.Vertices[n];
            if(!ZoneDef.Touchable(v.Kind)) continue;
            low = Vector3.Min(low, v.Rest);
            high = Vector3.Max(high, v.Rest);
            foreach(var bone in v.Bones) if(!bones.Contains(bone)) bones.Add(bone);
        }
        return bones.Count == 0 ? (Vector3.Zero, Vector3.Zero, Array.Empty<int>()) : ((low + high) / 2, (high - low) / 2, bones.ToArray());
    }
}

internal sealed partial class SkinCloud {
    /// <summary>One character's bones as they are now, for a pick: each asked for once, when it's first needed.</summary>
    internal sealed class PickState {
        public bool[] Near = Array.Empty<bool>();
        public byte[] Known = Array.Empty<byte>();   // (0: not asked yet, 1: found, 2: not found)
        public Vector3[] At = Array.Empty<Vector3>(), Grow = Array.Empty<Vector3>();
        public Quaternion[] Turn = Array.Empty<Quaternion>(), RestUndo = Array.Empty<Quaternion>();
        public Matrix4x4[] Move = Array.Empty<Matrix4x4>();   // (from the rest pose to now, in one)
        public PickState(int bones, int patches) {
            Near = new bool[patches];
            Known = new byte[bones];
            At = new Vector3[bones]; Grow = new Vector3[bones];
            Turn = new Quaternion[bones]; RestUndo = new Quaternion[bones];
            Move = new Matrix4x4[bones];
        }
    }
}

// Picking parts on the body itself, on the points or on the surface (SkinSurfaceGame.cs).
/// <summary>Picks body parts, skin vertices, and surface triangles under the mouse with depth occlusion against nearer skin.</summary>
internal sealed partial class SkinPicker() {
    private long pickPatchesAll, pickPatchesNear;
    private long pickPointsSeen, pickBodiesSeen, pickCalls;   // (for the timing log: how much a pick looks at)

    internal void SayPicks(long frames) {
        if(pickCalls > 0) Log.Trace("perf", $"picks: {pickCalls} ({pickCalls / (double)frames * 100:0}% of frames), {pickBodiesSeen / (double)pickCalls:0.0} bodies and {pickPointsSeen / (double)pickCalls:0} skin points looked at each ({pickPatchesNear / (double)pickCalls:0} of {pickPatchesAll / (double)pickCalls:0} patches near the mouse)");
        pickCalls = pickBodiesSeen = pickPointsSeen = pickPatchesAll = pickPatchesNear = 0;
    }
}

internal static partial class SkinPoints {
    /// <summary>A hand point where it is with the bones as they are (model space).</summary>
    internal static unsafe bool HandPointNow(Body body, PoseView pose, HandPoint hp, out Vector3 at, out int topIndex, float grow = 1) {
        at = Vector3.Zero; topIndex = -1;
        var total = 0f;
        var slots = hp.Slots(BoneNames(body, pose), out var top);
        for(var k = 0; k < slots.Length; k++) {
            var index = slots[k];
            if(!Read(pose, index, out var boneAt, out var turn)) continue;
            if(index == top) topIndex = index;
            at += (boneAt + Vector3.Transform(hp.Locals[k] * grow, turn)) * hp.Weights[k];
            total += hp.Weights[k];
        }
        if(total < 1e-4f) return false;
        at /= total;
        return true;
    }
}
