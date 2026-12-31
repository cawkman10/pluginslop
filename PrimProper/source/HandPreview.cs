using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace GrabbySlappy;

/// <summary>One posed vertex position and alpha opacity in a world-space ghost hand mesh.</summary>
internal readonly record struct GhostVertex(Vector3 At, float Opacity);
/// <summary>World-space triangles and pending skin snapshots for one hover hand preview frame.</summary>
internal sealed class GhostMesh {
    private readonly List<GhostVertex> vertices = new();
    private readonly List<int> indices = new();
    private readonly List<GhostSkin> skins = new();
    internal IReadOnlyList<GhostSkin> Skins => skins;
    internal int Count => indices.Count + skins.Count;

    internal void AddSkin(GhostSkin skin) => skins.Add(skin);

    internal void Clear() {
        vertices.Clear();
        indices.Clear();
        skins.Clear();
    }
}
