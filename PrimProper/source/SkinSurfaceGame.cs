using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Ape.Posing;
using FFXIVClientStructs.Havok.Animation.Rig;
using SurfacePick = GrabbySlappy.SkinCloud.SurfacePick;

namespace GrabbySlappy;

// What's done on the skin's surface (SkinSurfaces.cs). The mouse picks on it (SurfacePickAll): the triangle under the cursor
// nearest the camera - never skin behind it. A hand resting on the skin lands on it (AnchorSurface): on that triangle,
// facing its outside, with the skin round it walked along the surface - never through the body to the other side.

/// <summary>Where a pick hit a character's surface: the surface (another than the skin's Surface now: dropped or built
/// again since - not to be used), the triangle, its corners' weights there, and the side clicked - +1 its outside faced the
/// camera, -1 its inside (a sheet's other side, a lining). default (no Mesh): not on a surface.</summary>
internal readonly record struct SurfaceHit(SurfaceMesh? Mesh, int Tri, Vector3 Bary, int Side);

internal sealed partial class SkinCloud {
    /// <summary>A pick's working arrays over one surface - the UI side's own (the bone update keeps its own): made for that
    /// surface, made again when the skin's surface is another one. Each bone, patch and vertex is worked out at most once a
    /// pick (Round), whichever spot asked for it first.</summary>
    internal sealed class SurfacePick {
        public readonly SurfaceMesh Mesh;
        public readonly Vector3[] World;          // per vertex: where it is now (world)
        public readonly Vector2[] Screen;
        public readonly float[] Depth;            // (m from the camera)
        public readonly bool[] Ok;                // worked out, and in front of the camera
        public readonly bool[] Clear;             // not there to the mouse: your arm that's busy, the hair in a kiss or refused, a Lalafell's parts
        public readonly sbyte[] Limb;             // the arm (or its hand) it's on: 0 left, 1 right, -1 neither
        public readonly int[] VertexRound, PatchRound, BoneRound;
        public readonly Matrix4x4[] Bone;         // per bone: from the rest pose to where it is now, in the world
        public readonly bool[] BoneOk;
        public readonly bool[] Near;              // per patch: covers the spot looked at now
        public readonly int[] Fresh;              // the vertices just worked out, to put on the screen
        public readonly Func<int, bool> Opaque;   // (a triangle with two or more corners Clear: not there - the skin behind it is)

        public SurfacePick(SurfaceMesh mesh, List<string> boneNames) {
            Mesh = mesh;
            var n = mesh.Rest.Length;
            World = new Vector3[n]; Screen = new Vector2[n]; Depth = new float[n];
            Ok = new bool[n]; Clear = new bool[n]; Limb = new sbyte[n]; VertexRound = new int[n]; Fresh = new int[n];
            Near = new bool[mesh.Patches.Length]; PatchRound = new int[mesh.Patches.Length];
            var bones = boneNames.Count;
            Bone = new Matrix4x4[bones]; BoneOk = new bool[bones]; BoneRound = new int[bones];
            var sides = new sbyte[bones];
            for(var b = 0; b < bones; b++) sides[b] = (sbyte)ArmOrHandSide(boneNames[b]);
            for(var v = 0; v < n; v++) { var main = mesh.MainBone(v); Limb[v] = main >= 0 && main < bones ? sides[main] : (sbyte)-1; }
            Opaque = t => {
                var tri = Mesh.Tri;
                return (Clear[tri[t * 3]] ? 1 : 0) + (Clear[tri[t * 3 + 1]] ? 1 : 0) + (Clear[tri[t * 3 + 2]] ? 1 : 0) < 2;
            };
        }
    }
}

internal sealed partial class SkinCloud {
    /// <summary>A landing's working arrays over one surface - the bone update's own (the pick keeps its own): made for that
    /// surface, made again when the skin's surface is another one. Each vertex is worked out at most once a landing (Round).</summary>
    internal sealed class SurfaceLanding {
        public readonly SurfaceMesh Mesh;
        public readonly Vector3[] Now;            // per vertex: where it is now (its character's model space; NaN: its bones not found)
        public readonly int[] VertexRound;
        public readonly Vector3[] PatchAt;        // per patch: its middle at rest (model space; NaN: its bone's rest not known)
        public readonly List<int> Flood;
        public readonly Func<int, bool>[] OffArm; // (per hand side: a vertex not on that arm's own skin - the flood's, made once)
        public readonly int[] FloodMark;          // (per vertex: FloodRound - in the flood a wheel's slide stays within)
        public readonly int[] Tris;               // (the triangles looked at for the surface nearest a spot, TriCount of them)
        public readonly sbyte[] Signs;            // (per vertex of the flood: which way it faces against the surface's outward)

        public SurfaceLanding(SurfaceMesh mesh, SkinCloud cloud) {
            Mesh = mesh;
            Now = new Vector3[mesh.Rest.Length];
            VertexRound = new int[mesh.Rest.Length];
            Flood = new(mesh.Rest.Length);
            Tris = new int[mesh.TriCount];   // (each triangle belongs to one patch or is loose)
            FloodMark = new int[mesh.Rest.Length];
            Signs = new sbyte[mesh.Rest.Length];
            PatchAt = new Vector3[mesh.Patches.Length];
            for(var p = 0; p < PatchAt.Length; p++) {
                var (bone, local, _) = mesh.Patches[p];
                PatchAt[p] = bone < cloud.BoneNames.Count && cloud.Rest.TryGetValue(cloud.BoneNames[bone], out var rest)
                    ? rest.At + Vector3.Transform(local, rest.Turn) : new Vector3(float.NaN);
            }
            OffArm = new Func<int, bool>[] { v => mesh.ArmSide[v] != 0, v => mesh.ArmSide[v] != 1 };
        }
    }
}
