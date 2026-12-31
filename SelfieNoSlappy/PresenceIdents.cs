using System;
using System.Collections.Generic;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;

namespace PhoneSelfie;

// Who somebody is: you, and the players around by their character hash (what pairs call each other by).
internal static partial class Presence {
    /// <summary>You - in GPose the character there that's yours: the puppet, else your copy. Looked for once a phase.</summary>
    /// <param name="puppet">Who your hands are in GPose, 0: nobody else.</param>
    internal static IGameObject? You(nint puppet) {
        var self = Objects.LocalPlayer;
        if(self == null || !Client.IsGPosing) return self;
        var asked = (AsOf, puppet, self.Address);
        if(asked == youAsked) {
            if(you == 0) return null;
            if(Place(you) is >= 0 and var place && Objects[place] is { } still && still.Address == you) return still;
        }
        var found = InGpose(self, puppet);
        (youAsked, you) = (asked, found?.Address ?? 0);
        return found;
    }
    private static (int, nint, nint) youAsked;
    private static nint you;

    private static IGameObject? InGpose(IGameObject self, nint puppet) {
        if(puppet != 0) foreach(var obj in Objects) if(obj.Address == puppet && obj is ICharacter) return obj;
        return CopyOf(self);
    }
}
