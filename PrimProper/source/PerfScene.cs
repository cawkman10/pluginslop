using System.Linq;
using Dalamud.Game.ClientState.Objects.Enums;
using static GrabbySlappy.Perf;

namespace GrabbySlappy;

/// <summary>What's going on while times are taken: how much there is of everything.</summary>
internal sealed class PerfScene(Pairs pairs, Scene scene, LegMeasures legs, Props props) {
    internal PerfDoing Doing() => PerfDoing.Idle;

    /// <param name="part">The props in the scene too: only the recorder asks for them.</param>
    internal PerfCounts Count(bool part) {
        int players = 0, pairsHere = 0;
        foreach(var obj in Objects) if(obj.ObjectKind == ObjectKind.Pc) players++;
        foreach(var remote in pairs.All) if(remote.Owner != 0) pairsHere++;
        return new(players, pairsHere, 0, 0, scene.Stances.Count, 0, 0, 0, 0, 0, SkinCount, Followed.Count, legs.Count, 0, part ? props.All.Count(i => !i.Going) : 0, 0, null);
    }
}
