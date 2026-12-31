using System.Numerics;

namespace PhoneSelfie;

/// <summary>Posed legs: each bone as we left it at the very end of the bone update, and as it was drawn after that (Customize+ & co). Kept apart from
/// Body.Pre: a hand on someone (or a leash on their skin) takes that again halfway through the next frame, before the legs are posed - still standing. Put
/// right by that, someone on their knees went up 12 cm as soon as a hand was on them. No game in here (tests/LegsDrawn).</summary>
internal sealed class LegsDrawn {
    private Matrix4x4[]? drawn;
    private int leftFrame = -10, drawnFrame = -10;

    /// <summary>(UI) as drawn, after they were last left.</summary>
    internal void Drawn(Matrix4x4[] bones) { drawn = bones; drawnFrame = leftFrame; }
}
