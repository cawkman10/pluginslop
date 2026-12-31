using System;
using System.Collections.Generic;
using System.Numerics;
using FFXIVClientStructs.Havok.Animation.Rig;

namespace GrabbySlappy;

internal static class DroolMesh {
    internal const string TongueEnd = "j_f_bero_03";   // (the tongue's last bone)

    // The face is read with the same model masks, rest skeleton and race
    // deformations as the body. Keep its selectable surfaces separate.
    internal sealed class DroolSurface {
        public readonly List<HandPoint> Points = new();
        public readonly List<Vector3> WireRest = new();
        public readonly List<(int A, int B, int C)> Triangles = new();
    }

    internal static bool ValidDroolRest(Vector3 p) => p.LengthSquared() is > 0 and < 25;

    internal static bool IsTongueBone(string name) =>
        name.StartsWith("j_f_bero_", StringComparison.Ordinal) || name.StartsWith("j_bero_", StringComparison.Ordinal);
    internal static bool IsDroolBone(string name) => IsTongueBone(name) ||
        (name.StartsWith("j_", StringComparison.Ordinal) && name.Contains("lip_", StringComparison.Ordinal));

    internal static void CollectDroolMesh(SkinCloud cloud, SkinMesh mesh, bool reshaped, Func<string, SkinRaces.Affine>? oldShape) {
        var kinds = Array.ConvertAll(mesh.Bones, b => IsTongueBone(b) ? 2 : IsDroolBone(b) ? 1 : 0);
        var map = new int[mesh.Vertices.Count]; // positive lip, negative tongue, zero outside
        for(var i = 0; i < map.Length; i++) {
            var vertex = mesh.Vertices[i];
            var slots = vertex.Indices;
            var weights = vertex.Weights;
            var count = Math.Min(slots.Length, weights.Length);
            float lip = 0, tongue = 0;
            for(var k = 0; k < count; k++) {
                if(slots[k] >= kinds.Length) continue;
                if(kinds[slots[k]] == 2) tongue += weights[k];
                else if(kinds[slots[k]] == 1) lip += weights[k];
            }
            if(Math.Max(lip, tongue) < .20f) continue;
            var point = HandPointOf(cloud, mesh, i, string.Empty, reshaped);
            if(point == null || !ValidDroolRest(point.Rest) || !Array.Exists(point.Bones, IsDroolBone)) continue;
            // Undo the rest scale too, before applying the live scale for each bone.
            for(var k = 0; k < point.Bones.Length; k++) point.Locals[k] /= cloud.Rest[point.Bones[k]].Scale;
            var surface = tongue > lip ? cloud.Tongue : cloud.Lip;
            surface.Points.Add(point);
            surface.WireRest.Add(SavedRest(point, vertex.Position, oldShape));
            map[i] = tongue > lip ? -surface.Points.Count : surface.Points.Count;
        }
        var indices = mesh.Triangles.Span;
        for(var i = 0; i + 2 < indices.Length; i += 3) {
            var a = indices[i]; var b = indices[i + 1]; var c = indices[i + 2];
            if(a < 0 || b < 0 || c < 0) continue;
            a = map[a]; b = map[b]; c = map[c];
            if(a > 0 && b > 0 && c > 0) cloud.Lip.Triangles.Add((a - 1, b - 1, c - 1));
            if(a < 0 && b < 0 && c < 0) cloud.Tongue.Triangles.Add((-a - 1, -b - 1, -c - 1));
        }
    }
}
