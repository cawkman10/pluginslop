using System;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

// Room for the sounds: the clips are dry - the game's own sounds go through its engine and come out with a space around
// them. Here: a reverb every sound can send into (a stereo Freeverb - combs and all-passes - after a short pre-delay),
// more of it the further off a sound is; and a sound further off duller too (its highs rolled off). Which sounds: the
// DPS impacts of whoever has Room echo ticked (the one entered's - sent to pairs) - or, the dev's tick, all of yours.
// How it sounds: the dev window's Sound FX tab.
internal static class SoundFx {
    /// <summary>One sound's room: how muffled (a one-pole low-pass's step, 1: none) and how much of it goes to the reverb.</summary>
    internal static (float Smooth, float Send) Room(Settings config, float? distance) {
        var far = Math.Clamp(config.SoundDistance, 5f, 35f);
        var t = distance is { } d ? Math.Clamp(d / far, 0f, 1f) : 0f;
        var cutoff = 18000f + (Math.Clamp(config.SfxFarCutoff, 500f, 18000f) - 18000f) * t * Math.Clamp(config.SfxMuffle, 0f, 1f);
        var smooth = 1f - MathF.Exp(-2f * MathF.PI * cutoff / SoundRate);
        var send = 1f + Math.Clamp(config.SfxFarReverb, 0f, 3f) * t;
        return (Math.Clamp(smooth, 0.01f, 1f), send);
    }

    /// <summary>The reverb as it's set now.</summary>
    internal static ReverbSet Reverb(Settings config) => new(Math.Clamp(config.SfxReverb, 0f, 1.5f), Math.Clamp(config.SfxRoom, 0f, 1f), Math.Clamp(config.SfxDamp, 0f, 1f),
        Math.Clamp(config.SfxWidth, 0f, 1f), (int)(Math.Clamp(config.SfxPreDelayMs, 0f, 100f) * SoundRate / 1000f));
}
