using System;
using System.Collections.Generic;

namespace GrabbySlappy;

/// <summary>Whoever's legs are posed - crouched, on a bike, cuffed - is measured where they are really drawn.</summary>
internal sealed class LegMeasures(LegMeasures.Needs needs) {
    /// <param name="Add">Who's to be measured.</param>
    /// <param name="Legs">Their posed legs are taken at the very end of the frame.</param>
    internal sealed record Needs(Action<List<nint>> Add, Func<nint, bool> Legs);

    private nint[] measured = Array.Empty<nint>();
    internal int Count => measured.Length;

    /// <summary>(The bone update, once the bodies are posed) who it is this frame.</summary>
    internal void Find() {
        using var lent = Spare.List(out List<nint> now);
        needs.Add(now);
        measured = Spare.Same(measured, now);
    }

    /// <summary>(The bone update, last) their bones as we leave them.</summary>
    internal void Record() {
        foreach(var actor in measured) {
            if(!Presence.Has(actor)) continue;
            var legs = needs.Legs(actor);
            if(legs || !Follows(actor)) RecordPre(actor);
            Follow(actor);
            if(legs && BodyFor(actor) is { Pre: { } left } body) body.Legs.Left(left, renderFrame);
        }
    }
}
