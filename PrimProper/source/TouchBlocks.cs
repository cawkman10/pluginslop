using System;
using System.Collections.Generic;
using System.Numerics;

namespace GrabbySlappy;

internal sealed partial class SkinCloud {
    private TouchBlocks? blocks;
    /// <summary>(Made as the skin's read; one put together some other way: when it's first asked for.)</summary>
    internal TouchBlocks Blocks => blocks is { } had && had.Many == Vertices.Count ? had : blocks = new(this);
}

/// <summary>A skin's points in little blocks, for hands on people: a look for what's at the mouse, or round a spot, works out the points of a few of them
/// instead of all twelve thousand. A block's only left out where none of its points can be there, so what's found is the same.</summary>
internal sealed class TouchBlocks {
    internal readonly record struct Block(int[] Points, Vector3 Middle, Vector3 Half, Vector3 WireMiddle, Vector3 WireHalf, int[] Bones);
    private const float Size = .05f;

    internal readonly Block[] All;
    internal readonly Block[] Groups;                     // (all of a bone's: Points are the blocks')
    internal readonly int Many;
    private readonly sbyte[] arms;                        // (per bone: the arm it's of - 0 left, 1 right, -1 neither)

    internal TouchBlocks(SkinCloud cloud) {
        Many = cloud.Vertices.Count;
        arms = new sbyte[cloud.BoneNames.Count];
        for(var b = 0; b < arms.Length; b++) arms[b] = TouchSpots.ArmBone(cloud.BoneNames[b]) ? (sbyte)(cloud.BoneNames[b].EndsWith("_l", StringComparison.Ordinal) ? 0 : cloud.BoneNames[b].EndsWith("_r", StringComparison.Ordinal) ? 1 : -1) : (sbyte)-1;
        var by = new Dictionary<(int Bone, int X, int Y, int Z), List<int>>();
        for(var i = 0; i < Many; i++) {
            var v = cloud.Vertices[i];
            // (one that's nowhere is never found)
            if(!float.IsFinite(v.Rest.LengthSquared())) continue;
            var key = (TouchSpots.Main(v), (int)MathF.Floor(v.Rest.X / Size), (int)MathF.Floor(v.Rest.Y / Size), (int)MathF.Floor(v.Rest.Z / Size));
            if(!by.TryGetValue(key, out var its)) by[key] = its = new();
            its.Add(i);
        }
        All = new Block[by.Count];
        var many = 0;
        var bones = new List<int>();
        var ofBone = new Dictionary<int, List<int>>();
        foreach(var (key, points) in by) {
            if(!ofBone.TryGetValue(key.Bone, out var its)) ofBone[key.Bone] = its = new();
            its.Add(many);
            All[many++] = Box(points, points.ToArray());
        }
        Groups = new Block[ofBone.Count];
        many = 0;
        var all = new List<int>();
        foreach(var its in ofBone.Values) {
            all.Clear();
            foreach(var block in its) all.AddRange(All[block].Points);
            Groups[many++] = Box(all, its.ToArray());
        }

        Block Box(List<int> points, int[] named) {
            Vector3 low = new(float.MaxValue), high = new(float.MinValue), wireLow = low, wireHigh = high;
            bones.Clear();
            foreach(var i in points) {
                var v = cloud.Vertices[i];
                (low, high) = (Vector3.Min(low, v.Rest), Vector3.Max(high, v.Rest));
                if(float.IsFinite(v.WireRest.LengthSquared())) (wireLow, wireHigh) = (Vector3.Min(wireLow, v.WireRest), Vector3.Max(wireHigh, v.WireRest));
                for(var k = 0; k < v.Bones.Length; k++) if(!bones.Contains(v.Bones[k])) bones.Add(v.Bones[k]);
            }
            return new(named, (low + high) / 2, (high - low) / 2, (wireLow + wireHigh) / 2, (wireHigh - wireLow) / 2, bones.ToArray());
        }
    }

    /// <summary>How far a spot is from a box at rest, squared: 0 in it. (A hair less than it is: never a point too few.)</summary>
    internal static float Off(Vector3 at, Vector3 middle, Vector3 half) => MathF.Max(0, Vector3.Max(Vector3.Abs(at - middle) - half, Vector3.Zero).LengthSquared() * .9999f - 1e-9f);

    /// <summary>A ball all of a block's points are in, as they're posed now (their model space): each of them's somewhere between where its bones have it.
    /// False: none of its bones is there, nor its points.</summary>
    private static bool Ball(ReadOnlySpan<Matrix4x4> now, ReadOnlySpan<bool> found, in Block block, out Vector3 middle, out float radius) {
        (middle, radius) = (default, 0);
        var many = 0;
        foreach(var bone in block.Bones) if(found[bone]) { middle += Vector3.Transform(block.Middle, now[bone]); many++; }
        if(many == 0) return false;
        middle /= many;
        foreach(var bone in block.Bones) {
            if(!found[bone]) continue;
            ref readonly var m = ref now[bone];
            var half = Vector3.Abs(new(m.M11, m.M12, m.M13)) * block.Half.X + Vector3.Abs(new(m.M21, m.M22, m.M23)) * block.Half.Y + Vector3.Abs(new(m.M31, m.M32, m.M33)) * block.Half.Z;
            radius = MathF.Max(radius, Vector3.Distance(Vector3.Transform(block.Middle, m), middle) + half.Length());
        }
        radius = radius * 1.001f + .0005f;
        return true;
    }

    /// <summary>The blocks some of whose points may be within so far of a line, as they're posed now (their model space; along: 1 long).</summary>
    internal void Along(SkinNow skins, Body body, PoseView pose, SkinCloud cloud, Vector3 from, Vector3 along, float wide, List<int> into) {
        into.Clear();
        if(now.Length < arms.Length) (now, found) = (new Matrix4x4[arms.Length], new bool[arms.Length]);
        for(var b = 0; b < arms.Length; b++) found[b] = skins.SkinBoneNow(body, pose, cloud, b, out now[b]);
        foreach(ref readonly var group in Groups.AsSpan()) {
            if(!Near(group)) continue;
            foreach(var block in group.Points) if(Near(All[block])) into.Add(block);
        }

        // (a bone gone wrong: no number, and no leaving it out by that)
        bool Near(in Block block) => Ball(now, found, block, out var middle, out var radius) && !(Vector3.Cross(middle - from, along).LengthSquared() > (radius + wide) * (radius + wide));
    }
    private Matrix4x4[] now = [];                         // (the look's own, the frame's thread)
    private bool[] found = [];

    /// <summary>The points within so far of a spot at rest, in the skin's own order.</summary>
    internal void Round(SkinCloud cloud, Vector3 at, float far, List<int> into) {
        into.Clear();
        foreach(ref readonly var block in All.AsSpan())
            if(Off(at, block.Middle, block.Half) <= far * far)
                foreach(var i in block.Points) if(!(Vector3.DistanceSquared(cloud.Vertices[i].Rest, at) > far * far)) into.Add(i);
        into.Sort();
    }

    internal bool ArmOf(SkinVertex v, int side) => TouchSpots.Main(v) is >= 0 and var bone && bone < arms.Length && arms[bone] == side;
}
