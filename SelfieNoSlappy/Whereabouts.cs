using Dalamud.Game.ClientState.Conditions;

namespace PhoneSelfie;

/// <summary>Where you are, as far as it says what may go on: a duty, a match, a cutscene, between two areas.</summary>
internal static class Whereabouts {

    /// <summary>Characters can be posed this frame: logged in, not logging out, not between areas - while the game's
    /// taking characters away, one remembered from the frame's update can already be gone (reading it crashed the game).</summary>
    internal static bool WorldSteady() =>
        Client.IsLoggedIn && !Conditions[ConditionFlag.LoggingOut]
        && !Conditions[ConditionFlag.BetweenAreas] && !Conditions[ConditionFlag.BetweenAreas51];
}
