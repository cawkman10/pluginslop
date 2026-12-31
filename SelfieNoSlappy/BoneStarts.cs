using System.Collections.Generic;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace PhoneSelfie;

/// <summary>What's been posed so far this frame: the phone's arm first, the free hand's sign after it.</summary>
internal sealed class BoneStarts {
    private readonly Dictionary<nint, HashSet<int>> posed = ByAddress.Map<HashSet<int>>();

    internal void ClearPosed() { foreach(var bones in posed.Values) bones.Clear(); }

    internal HashSet<int> Claim(nint actor) {
        if(!posed.TryGetValue(actor, out var bones)) posed[actor] = bones = new HashSet<int>();
        return bones;
    }

    internal bool Posed(nint actor, int index) => posed.TryGetValue(actor, out var bones) && bones.Contains(index);

    /// <summary>A bone's start: as it is if it's been posed this frame, else put back as the game had it.</summary>
    internal hkQsTransformf StartAfterHands(Body body, nint actor, int index, hkQsTransformf current) =>
        Posed(actor, index) ? current : StartLowered(body, actor, index, current);

    /// <summary>What was written on top of what: a bone that was posed already keeps the game's pose under it.</summary>
    internal void RememberAfterHands(Body body, nint actor, int index, hkQsTransformf start, hkQsTransformf result, bool touched) {
        if(Posed(actor, index)) {
            if(touched && body.Last.TryGetValue(index, out var had) && had.Valid)
                body.Last[index] = new Written { Valid = true, Base = had.Base, Result = result };
            return;
        }
        RememberLowered(body, actor, index, start, result, touched);
    }
}

internal static unsafe partial class Skeletons {
    internal static Dalamud.Game.ClientState.Objects.Types.IGameObject? SelfActor() => Presence.You(0);
}
