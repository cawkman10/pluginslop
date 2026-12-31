using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Ape;
using FFXIVClientStructs.Havok.Animation.Rig;

namespace GrabbySlappy;

internal static partial class SkinLibrary {
    private const string EveShaftMaterial = "eve_futa";
    // (each ball's bones - both, whichever the body has: the penis models weight the balls to iv_kougan, some bodies to
    // the physics one)
    private static readonly string[][] BallBoneNames = { new[] { "iv_kougan_l", "iv_kintama_phys_l" }, new[] { "iv_kougan_r", "iv_kintama_phys_r" } };

    // (Eve's, read with the skin: the parts under her shaft, and the shaft round each joint - its bones run along its underside, not its middle)
    internal sealed class ShaftFit {
        public int[] Points = Array.Empty<int>();                    // (their skin points: into SkinCloud.Vertices)
        // (worked out once, as the skin's read: every frame needs only where the few bones they hang off are now)
        public (string Name, int Ball)[] Bones = Array.Empty<(string, int)>();      // (Ball: which of the ball bones - side * 2 + which; -1: none)
        public (int From, int To)[] PointHangs = Array.Empty<(int, int)>();         // (each point's stretch of Hangs)
        public (int Bone, Vector3 Local, float Weight)[] Hangs = Array.Empty<(int, Vector3, float)>();   // (the point in that bone's own space, at rest)
        public (Vector3 At, Quaternion Turn, Vector3 Scale)[] Now = Array.Empty<(Vector3, Quaternion, Vector3)>();   // (this frame's, by Bones)
        public Sweep[] Under = [];   // (one place per skin point, filled beside Now)
        public readonly float[] Radius = new float[ErectBones.Length];   // (m, model, hard: how thick about its own middle)
        public readonly float[] Up = new float[ErectBones.Length];       // (m, model, hard: how far its middle sits off the bones, toward its top side)
    }

    private static ShaftFit? FitShaft(SkinCloud cloud) {
        var at = new Vector3[ErectBones.Length];
        for(var k = 0; k < at.Length; k++) { if(!cloud.Rest.TryGetValue(ErectBones[k], out var r)) return null; at[k] = r.At; }
        var fit = new ShaftFit();
        var points = new List<int>();
        var round = new List<Vector3>[at.Length];
        for(var k = 0; k < round.Length; k++) round[k] = new();
        for(var i = 0; i < cloud.Vertices.Count; i++) {
            var v = cloud.Vertices[i];
            if(v.Kind == ZoneKind.Balls) {
                // (not where they grow into the shaft: that goes with the shaft, and is read where the shaft was hard)
                var withShaft = 0f;
                for(var k = 0; k < v.Bones.Length; k++) if(Array.IndexOf(ErectBones, cloud.BoneNames[v.Bones[k]]) >= 0) withShaft += v.Weights[k];
                if(withShaft < 0.1f) points.Add(i);
                continue;
            }
            if(v.Kind != ZoneKind.Penis || v.Chain != 0) continue;
            // (off the shaft's line, by the joint it's nearest - past the last one: the end's): toward its top side, and the rest of it
            float best = float.MaxValue; var joint = 0; var offBy = Vector3.Zero; var top = Vector3.UnitY;
            for(var k = 1; k < at.Length; k++) {
                var piece = at[k] - at[k - 1];
                var length2 = piece.LengthSquared();
                if(length2 < 1e-12f) continue;
                var t = Vector3.Dot(v.Rest - at[k - 1], piece) / length2;
                if(k > 1) t = MathF.Max(t, 0f);
                if(k < at.Length - 1) t = MathF.Min(t, 1f);
                var near = at[k - 1] + piece * t;
                var off = Vector3.Distance(v.Rest, near);
                if(off < best) {
                    best = off; joint = t < 0.5f ? k - 1 : k; offBy = v.Rest - near;
                    var way = piece / MathF.Sqrt(length2);
                    top = SafeNormal(Vector3.UnitY - way * Vector3.Dot(Vector3.UnitY, way), Vector3.UnitY);
                }
            }
            if(best == float.MaxValue) continue;
            var up = Vector3.Dot(offBy, top);
            // Fold both sides into the same cross section, with the top along Y.
            round[joint].Add(new((offBy - top * up).Length(), up, 0));
        }
        if(points.Count < 8) return null;
        var found = false;
        for(var k = 0; k < at.Length; k++) {
            // (too few points round a joint - the root: the nearest joint's)
            var from = k;
            for(var j = 1; round[from].Count < 8 && j < at.Length; j++) from = k - j >= 0 && round[k - j].Count >= 8 ? k - j : k + j < at.Length ? k + j : from;
            var list = round[from];
            if(list.Count < 8) continue;
            var middle = 0f;
            foreach(var p in list) middle += p.Y / list.Count;
            using var lent = Spare.Array(list.Count, out float[] far);
            if(!Ape.HandSeat.Band(CollectionsMarshal.AsSpan(list), Vector3.UnitY * middle, Vector3.UnitZ, 0,
                float.PositiveInfinity, .5f, far, out var radius)) continue;
            fit.Up[k] = middle;
            fit.Radius[k] = radius;
            found = true;
        }
        if(!found) return null;
        fit.Points = points.ToArray();
        HangPoints(cloud, fit);
        return fit;
    }

    /// <summary>Which bones the parts under the shaft hang off, and each of their points in those bones' own space.</summary>
    private static void HangPoints(SkinCloud cloud, ShaftFit fit) {
        var bones = new List<(string, int)>();
        var known = new Dictionary<int, int>();
        var hangs = new List<(int, Vector3, float)>();
        fit.PointHangs = new (int, int)[fit.Points.Length];
        fit.Under = new Sweep[fit.Points.Length];
        for(var i = 0; i < fit.Points.Length; i++) {
            var v = cloud.Vertices[fit.Points[i]];
            var from = hangs.Count;
            for(var k = 0; k < v.Bones.Length; k++) {
                var name = cloud.BoneNames[v.Bones[k]];
                if(!known.TryGetValue(v.Bones[k], out var slot)) {
                    known[v.Bones[k]] = slot = bones.Count;
                    var ball = -1;
                    for(var side = 0; side < 2; side++) if(Array.IndexOf(BallBoneNames[side], name) is >= 0 and var j) ball = side * 2 + j;
                    bones.Add((name, ball));
                }
                if(cloud.Rest.TryGetValue(name, out var rest)) hangs.Add((slot, Vector3.Transform(v.Rest - rest.At, Quaternion.Inverse(rest.Turn)) / rest.Scale, v.Weights[k]));
            }
            fit.PointHangs[i] = (from, hangs.Count);
        }
        fit.Bones = bones.ToArray();
        fit.Hangs = hangs.ToArray();
        fit.Now = new (Vector3, Quaternion, Vector3)[bones.Count];
    }

    /// <summary>(As the skin's read) whether the erect shaft worn is Eve's own: the mesh with her material is the shaft - not
    /// just its root, with another mod's shaft put on it. (Something worn over it covers as much as it does: still hers.)</summary>
    private static bool EveShaftWorn(SkinCandidates found, HashSet<string> eves) {
        int hers = 0, others = 0;
        if(found.Groups.TryGetValue(ZoneKind.Penis, out var shafts))
            foreach(var (mesh, list) in shafts) {
                using var erect = new Ape.PooledList<SkinCandidate>();
                foreach(ref readonly var v in list.Span) if(Array.IndexOf(ErectBones, found.Names[v.PartBone]) >= 0) erect.Add(v);
                var covers = Coverage(erect.Span);
                if(eves.Contains(mesh)) hers = Math.Max(hers, covers); else others = Math.Max(others, covers);
            }
        return hers > 0 && hers * 2 >= others;
    }
}
