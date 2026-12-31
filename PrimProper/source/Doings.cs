using System;
using System.Collections.Generic;

namespace GrabbySlappy;

/// <summary>Reports active plugin interactions each frame to the action watch so starts and ends are logged.</summary>
internal sealed class Doings(Names names, Holds holds, Phone phone, Fight fight,
    Dictionary<string, RemotePlayer>.ValueCollection pairs) {
    /// <summary>(Every frame, UI, last.) All that's going on, shown to the watch: what's new or over makes a line.</summary>
    internal void WatchActions() {
        if(ActionWatch.Now is not { } watch) return;
        watch.Begin(clock.Elapsed.TotalSeconds);
        var me = SelfActor()?.Address ?? 0;
        if(me != 0) {
            if(SupportLog.Now is { LoggedOut: true } && Moment.LoggedIn) SupportSessions.Next();
            watch.See(new("zone", 0, 0, (int)Client.TerritoryType, 0), 0, static (_, d) => $"in zone {d.What}");
            if(Moment.GPosing) watch.See(new("gpose", 0, 0, 0, 0), 0, static (_, _) => "in GPose");
            if(phone.IsOut) watch.See(new("phone", 0, 0, 0, 0), 0, static (_, _) => "your phone's out");
            if(fight.On) watch.See(new("fight", 0, 0, 0, 0), 0, static (_, _) => "you're in a fight");
            if(fight.Down) watch.See(new("fight", 0, 0, 1, 0), 0, static (_, _) => "you're knocked out");
            WatchHands(watch, me, holds.Own);
        }
        foreach(var remote in pairs) if(remote.Owner != 0) WatchHands(watch, remote.Owner, remote.Hands);
        if(Moment.GPosing) foreach(var (who, held) in holds.Others) WatchHands(watch, who, held);
        watch.End();
    }

    private void WatchHands(ActionWatch watch, nint who, HandSlots held) {
        foreach(var hold in held) {
            if(hold is not { Releasing: false, Test: false } || hold.Actor == 0) continue;
            watch.See(new("hands", who, hold.Actor, hold.Zone, hold.Side), names, static (p, d) => $"{p.AsOf(d.Who)}, {WhichHand(d.Side)}: on {p.AsOf(d.Whom)}, {PartOf(d.What)}");
        }
    }

    private static string WhichHand(int side) => side == 0 ? "left hand" : "right hand";
    private static string PartOf(int zone) => zone >= 0 && zone < ZoneDef.All.Length ? ZoneDef.All[zone].Name : "skin";
}

// The versions and the crash note need the game. SupportLog.cs also builds without it.
/// <summary>Starts, rotates, and stops support log sessions and formats their version and settings headers.</summary>
internal static partial class SupportSessions {
    /// <summary>Another character's here: a file of their own.</summary>
    internal static void Next() {
        if(SupportLog.Now?.NewSession(Versions()) is { } file) CrashNote.Now?.LogIs(file);
    }

    internal static string Versions() =>
        $"{PluginInfo.PluginName} {PluginInfo.BuildVersion}, Dalamud {typeof(Dalamud.Plugin.IDalamudPluginInterface).Assembly.GetName().Version}, .NET {Environment.Version}, Windows {Environment.OSVersion.Version}, game in {Client.ClientLanguage}";
}
