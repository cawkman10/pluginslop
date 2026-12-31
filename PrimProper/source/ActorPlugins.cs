using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Plugin.Ipc;

namespace GrabbySlappy;

// Object calls stay on the tick. ResolvePaths only reads a collection's cache.
internal sealed partial class ModPaths {
    internal static Dictionary<string, HashSet<string>>? Files(ushort index) =>
        Interface.GetIpcSubscriber<ushort[], Dictionary<string, HashSet<string>>?[]>(ResourcePaths).InvokeFunc([index]) is [var files, ..] ? files : null;

    internal static Source Drawing(nint actor, nint draw) {
        try {
            var enabled = Interface.GetIpcSubscriber<bool>("Penumbra.GetEnabledState");
            if(!enabled.HasFunction || !enabled.InvokeFunc()) return default;
        } catch(Exception) { return default; }
        try {
            var (owner, (id, _)) = Interface.GetIpcSubscriber<nint, (nint, (Guid, string))>("Penumbra.GetDrawObjectInfo.V5").InvokeFunc(draw);
            return Source.Of(actor, owner, id);
        } catch(Exception) { return new(true, Guid.Empty); }   // (the tree still goes by the character)
    }

    internal static (int, string[], string[][]) ResolvePaths(Guid id, string[] games, string[] files) =>
        Interface.GetIpcSubscriber<Guid, string[], string[], (int, string[], string[][])>("Penumbra.ResolvePaths").InvokeFunc(id, games, files);

    internal static Func<string, string> ResolveFor(ushort index) {
        ICallGateSubscriber<string, int, string>? call = null;
        return game => (call ??= Interface.GetIpcSubscriber<string, int, string>(ResolveGameObjectPath)).InvokeFunc(game, index);
    }
}
