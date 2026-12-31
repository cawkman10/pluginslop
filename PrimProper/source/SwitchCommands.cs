using System;

namespace GrabbySlappy;

/// <summary>What's typed to turn the plugin, its log and the dev's tools on and off.</summary>
internal sealed class SwitchCommands(Settings config, Action save) {
    internal void Debug() {
        // (anyone: logging on / off - for a bug we can't see ourselves)
        config.DebugLog = !config.DebugLog;
        LoggingOn = config.DebugLog;
        save();
        Chat.Print($"[Prim & Proper] Debug logging {(config.DebugLog ? "enabled (run /slappy debug again to disable)." : "disabled.")}");
    }

    internal static void Mark() {
        Chat.Print(SupportLog.Now is { } log ? $"[Prim & Proper] mark {log.Mark()} is in the support log." : "[Prim & Proper] there's no support log right now.");
    }

    internal void Enabled(string arg) {
        // (the whole plugin on or off - as the switch in its window)
        var on = arg.Equals("toggle", StringComparison.OrdinalIgnoreCase) ? !config.Enabled : arg.Equals("on", StringComparison.OrdinalIgnoreCase);
        if(config.Enabled != on) { config.Enabled = on; save(); }
        Chat.Print($"[Prim & Proper] {(on ? "Enabled." : "Disabled. Use /slappy on to re-enable.")}");
    }
}
