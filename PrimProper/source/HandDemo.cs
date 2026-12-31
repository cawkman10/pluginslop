using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

// /slappy hand demo (dev): a small window to try other ways of placing a hand that rests on the skin, side by side with
// the usual one - how the skin under the mouse is picked, its thumb, how fast it turns (its fingers' way: HandWay.cs, no
// choice here - upstream's six ways went by its own aim, which this one's replaced). Only on this
// client and only while the plugin's loaded (nothing saved, nothing sent): a pair sees the usual way.
internal sealed class HandDemo {
    /// <summary>One way of placing them.</summary>
    /// <param name="Pick">The skin under the mouse (HandDemoWindow's list).</param>
    /// <param name="Shapes">The areas' own finger poses.</param>
    /// <param name="SteadyOwn">Your own body: the elbow kept steady whatever the setting.</param>
    /// <param name="Thumb">The open hand's thumb: laid level with the palm, then onto the skin.</param>
    /// <param name="ThumbSpread">Degrees out from the fingers' way.</param>
    internal sealed record Way(int Pick, float TurnEase, bool Shapes, bool SteadyOwn, bool Thumb, float ThumbSpread) {
        /// <summary>What everyone gets: the straight wrist, facing + wall picking, the thumb laid by the palm, your own elbow steady, the quicker
        /// turn - picked in game against the others.</summary>
        internal static Way Usual { get; } = new(3, 32f, true, true, true, 32f);
    }

    /// <summary>The one in use. It never changes, only another takes its place: the hands are posed on another thread than the window's.</summary>
    internal Way Now { get; private set; } = Way.Usual;
}
