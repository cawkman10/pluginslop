using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;

namespace GrabbySlappy;

/// <summary>Caches skin mesh picks during hover and drag and slides resting hands across skin, breasts, and butt.</summary>
internal sealed class GrabMesh() {

    private (nint Actor, ZoneKind Kind, int Side, int Vertex, SurfaceHit Hit)? lastPick;
    private DateTime lastPickAt;
    internal (nint Actor, ZoneKind Kind, int Vertex)? PickedWithin(double milliseconds) =>
        lastPick is { } pick && (DateTime.UtcNow - lastPickAt).TotalMilliseconds < milliseconds ? (pick.Actor, pick.Kind, pick.Vertex) : null;
}
