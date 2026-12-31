using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.SubKinds;

namespace GrabbySlappy;

/// <summary>What's asked over and over in a frame and stays as it is through one phase of it (Presence.AsOf): asked of Dalamud once a phase, on the
/// frame's own thread. Any other thread, or before the first phase: asked each time.</summary>
internal static class Moment {
    /// <summary>Never kept: something changes who's there or where you are without a phase beginning (tests).</summary>
    internal static bool Always { get; set; }

    private static int asOf = int.MinValue;
    private static bool gposing, loggedIn, between, leaving, has;
    private static IPlayerCharacter? you;
    private static nint youAt;

    /// <summary>What's kept is of this phase - looked at anew if it isn't. False: not to be kept.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool Fresh() => asOf == Presence.AsOf && Presence.OnFrame && !Always || Look();

    private static bool Look() {
        if(Always || !Presence.OnFrame) return false;
        gposing = Client.IsGPosing;
        loggedIn = Client.IsLoggedIn;
        between = Conditions[ConditionFlag.BetweenAreas] || Conditions[ConditionFlag.BetweenAreas51];
        leaving = Conditions[ConditionFlag.LoggingOut];
        you = Objects.LocalPlayer;
        youAt = you?.Address ?? 0;
        cameraKnown = false;
        asOf = Presence.AsOf;
        return true;
    }

    /// <summary>What's worked out from who's there may be kept till the phase is over.</summary>
    internal static bool Keeps => Fresh();

    internal static bool GPosing => Fresh() ? gposing : Client.IsGPosing;
    internal static bool LoggedIn => Fresh() ? loggedIn : Client.IsLoggedIn;
    internal static bool Between => Fresh() ? between : Conditions[ConditionFlag.BetweenAreas] || Conditions[ConditionFlag.BetweenAreas51];
    internal static bool Steady => Fresh() ? loggedIn && !leaving && !between
        : Client.IsLoggedIn && !Conditions[ConditionFlag.LoggingOut] && !Conditions[ConditionFlag.BetweenAreas] && !Conditions[ConditionFlag.BetweenAreas51];

    /// <summary>You. Null: not logged in - or gone in the middle of the phase.</summary>
    internal static IPlayerCharacter? You => Fresh() ? you is not null && Presence.Has(youAt) ? you : null : Objects.LocalPlayer;

    private static Vector3 camera;
    private static bool cameraKnown;
    internal static bool Camera(out Vector3 at) {
        if(!Fresh()) return GameCamera.LookCamera(out at);
        if(!cameraKnown) (has, cameraKnown) = (GameCamera.LookCamera(out camera), true);
        at = camera;
        return has;
    }
}
