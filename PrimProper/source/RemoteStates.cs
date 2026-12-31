using System.Collections.Generic;
using System.Text.Json;

namespace GrabbySlappy;

/// <summary>Pairs come with their first state and go again: whoever keeps something of theirs lets go of it here.</summary>
internal sealed class RemoteStates(Pairs pairs, StateIn stateIn, Consents consents, Refusals refusals, Props props, PropWords propWords) {
    /// <summary>What a pair says of themselves (<paramref name="d"/>: the state in their message).</summary>
    internal void Take(string uid, nint owner, JsonElement d) {
        if(pairs.ByCode.TryGetValue(uid, out var previous) && previous.BoundActor != 0 && previous.BoundActor != owner)
            Drop(uid);
        if(!pairs.ByCode.TryGetValue(uid, out var remote)) pairs.ByCode[uid] = remote = new RemotePlayer { Uid = uid };
        remote.BoundActor = owner;
        remote.Ident = pairs.IdentOf(owner);
        stateIn.Read(remote, d);
    }

    /// <summary>They've started again: they have nothing of yours any more, the props neither.</summary>
    internal void Restarted(string uid) => propWords.NewSession(uid);

    /// <summary>A pair left, unpaired or went elsewhere.</summary>
    internal void Drop(string uid) {
        if(!pairs.ByCode.Remove(uid, out var remote)) return;
        Log.Event("sync", $"{APair(uid)} dropped");
        consents.DropConsent(uid);
        refusals.Forget(uid);
        foreach(var item in props.All) item.Refused?.Remove(uid);
        remote.ClearOwner();
    }

    internal void DropAll() {
        foreach(var uid in new List<string>(pairs.ByCode.Keys)) Drop(uid);
    }
}
