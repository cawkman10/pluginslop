using System;

namespace PhoneSelfie;

/// <summary>The game poses bodies sixty times a second, whatever the screen draws. What hangs on a body is moved on at that pace too.</summary>
internal sealed class Pace {
    internal bool Due { get; private set; } = true;
    internal float Dt { get; private set; } = 1 / 60f;
    private float due, since;

    /// <summary>(Bone update, once a frame.)</summary>
    internal void Step(float dt) {
        const float step = 1 / 60f;
        due += dt;
        since += dt;
        Due = due >= step - .002f;
        if(!Due) return;
        Dt = MathF.Min(since, .1f);
        since = 0;
        due = Math.Clamp(due - step, -.001f, step / 2);
    }
}
