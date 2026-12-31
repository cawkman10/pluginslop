using System;
using System.Linq;
using System.Threading;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;

namespace PhoneSelfie;

// Penumbra started again - updated, reloaded: what we'd given it is gone, and has to be given again. Told on whatever thread, asked about
// in the frame: each start once.
internal static class PluginStarts {
    private static ICallGateSubscriber<object?>? penumbraStart;
    private static bool penumbraStarted;
    private static void OnPenumbraStart() => Volatile.Write(ref penumbraStarted, true);

    internal static void Listen() {
        try {
            penumbraStart = Interface.GetIpcSubscriber<object?>("Penumbra.Initialized");
            penumbraStart.Subscribe(OnPenumbraStart);
        } catch(Exception ex) { penumbraStart = null; Log.Warning($"[models] Penumbra starting can't be listened to: {ex}"); }
    }

    internal static void Unlisten() {
        try { penumbraStart?.Unsubscribe(OnPenumbraStart); } catch(Exception) { }
        penumbraStart = null;
    }

    /// <summary>Penumbra has started since this was last asked.</summary>
    internal static bool Penumbra() => Interlocked.Exchange(ref penumbraStarted, false);
}
