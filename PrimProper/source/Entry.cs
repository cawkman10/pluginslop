using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Newtonsoft.Json;

namespace GrabbySlappy;

/// <summary>What Dalamud loads. The original (Slappy &amp; Grabby) and this one take the same commands, hook the same things in the game and are the same
/// one to the sync server, so only one of them can run: while the original's on, there's a notice here and nothing else. Once it's off the plugin
/// itself (Plugin.cs) is started. The original turned on later: ours ends, and the notice is back.</summary>
public sealed class Entry : IDalamudPlugin {
    internal const string OriginalInternalName = "GrabbySlappy";
    private const string Command = "/proper";
    private const long LookEvery = 700, LookSeldom = 10_000;   // (ms: waiting for the original to go - or ours running: Dalamud tells when that's needed)

    private readonly object gate = new();
    private readonly WindowSystem windows = new("PrimProperNotice");
    private readonly Notice notice;
    private Plugin? running;
    private Task starting = Task.CompletedTask;
    private long lookAt;
    private int offFor;          // (looks in a row the original wasn't there: it's given one to finish unloading)
    private bool ended;          // (it ran, and has been stopped: what's static in it can't be started twice)
    private bool disposed;
    private volatile bool asked;   // (the menu's been asked for while it was still starting)
    private volatile bool changed; // (plugins were turned on or off)

    public Entry(IDalamudPluginInterface pluginInterface) {
        if(pluginInterface.Create<Services>() == null) throw new InvalidOperationException("Couldn't load Dalamud's services.");
        notice = new Notice();
        windows.AddWindow(notice);
        Commands.AddHandler(Command, new((_, args) => { if(running != null && args.Trim().Length > 0) Commands.ProcessCommand("/slappy " + args); else Open(); }) { HelpMessage = "Open Prim & Proper. Takes the same words as /slappy, which works too." });
        Interface.ActivePluginsChanged += PluginsChanged;
        if(OriginalOn()) {
            Hold();
            Framework.Update += Look;
            return;
        }
        // (it didn't load: Dalamud says so. The original's settings couldn't be taken over: the notice does, and what can be done)
        try { Start(); } catch(CarryOver.Trouble ex) { NotCarried(ex); } catch { Interface.ActivePluginsChanged -= PluginsChanged; Commands.RemoveHandler(Command); throw; }
        if(running == null && !holding) Hold();   // (the original came on meanwhile)
        Framework.Update += Look;
    }

    private static bool OriginalOn() {
        try { return Interface.InstalledPlugins.Any(p => p.InternalName == OriginalInternalName && p.IsLoaded); } catch(Exception) { return false; }
    }

    private void Start() {
        lock(gate) if(disposed) return;
        if(!fresh) CarryOver.Once();
        if(OriginalOn()) return;   // (back on meanwhile: Look sees to it)
        var made = new Plugin();
        lock(gate) {
            if(!disposed) running = made;
        }
        if(running == made) { if(asked) made.OpenMain(); asked = false; return; }
        made.Dispose();
    }

    // (going on without them, new ones would be saved, and these never be asked for again: a stranger to all of your pairs)
    private volatile bool fresh;
    private void NotCarried(CarryOver.Trouble ex) {
        failed = true;
        RawLog.Error(ex, "Prim & Proper couldn't take over Slappy & Grabby's settings.");
        notice.NotCarried = true;
        notice.Again = () => Retry(false);
        notice.Fresh = () => Retry(true);
        if(!holding) Hold();
    }
    private void Retry(bool without) {
        fresh = without;
        notice.NotCarried = false;
        failed = false;
    }

    /// <summary>The notice, instead of the plugin.</summary>
    private void Hold() {
        notice.Ended = ended;
        notice.IsOpen = true;
        Interface.UiBuilder.Draw += DrawNotice;
        Interface.UiBuilder.OpenMainUi += OpenNotice;
        Interface.UiBuilder.OpenConfigUi += OpenNotice;
        holding = true;
    }
    private bool holding;

    private void LetGo() {
        if(!holding) return;
        holding = false;
        notice.IsOpen = false;
        Interface.UiBuilder.Draw -= DrawNotice;
        Interface.UiBuilder.OpenMainUi -= OpenNotice;
        Interface.UiBuilder.OpenConfigUi -= OpenNotice;
    }

    private void Look(IFramework framework) {
        var now = Environment.TickCount64;
        if(now < lookAt && !changed || !starting.IsCompleted) return;
        changed = false;
        lookAt = now + (running != null ? LookSeldom : LookEvery);
        var on = OriginalOn();
        notice.OriginalOn = on;
        if(running != null) {
            if(!on) return;
            // (turned on beside ours: that one it is)
            var was = running;
            running = null;
            ended = true;
            try { was.Dispose(); } catch(Exception ex) { RawLog.Error(ex, "Prim & Proper couldn't be ended cleanly."); }
            Hold();
            return;
        }
        if(ended || failed) return;
        offFor = on ? 0 : offFor + 1;
        if(offFor < 2) return;
        // (as Dalamud would: off the game's thread)
        starting = Task.Run(() => {
            try {
                Start();
                if(running != null) Framework.RunOnFrameworkThread(LetGo);
            } catch(CarryOver.Trouble ex) { NotCarried(ex);
            } catch(Exception ex) {
                failed = true;
                notice.Failed = true;
                RawLog.Error(ex, "Prim & Proper couldn't be started.");
            }
        });
    }
    private volatile bool failed;

    private void Open() {
        if(running is { } on) on.OpenMain(); else { asked = !holding; OpenNotice(); }
    }
    private void OpenNotice() => notice.IsOpen = true;
    private void PluginsChanged(IActivePluginsChangedEventArgs what) => changed = true;
    private void DrawNotice() {
        var skin = GrabbySlappy.Look.Skin.Push();
        try { windows.Draw(); } finally { skin.Pop(); }
    }

    public void Dispose() {
        Plugin? was;
        lock(gate) disposed = true;
        Framework.Update -= Look;
        Interface.ActivePluginsChanged -= PluginsChanged;
        // (still being made: waited for, or it'd be made with Dalamud's services gone. It waits for nothing of the game's thread itself.
        // Longer than that: it ends itself as soon as it's there)
        try { starting.Wait(15_000); } catch(AggregateException) { }
        lock(gate) { was = running; running = null; }
        Commands.RemoveHandler(Command);
        LetGo();
        was?.Dispose();
        windows.RemoveAllWindows();
    }

    /// <summary>What's said while the original's on.</summary>
    private sealed class Notice() : Window("Prim & Proper###PrimProperNotice", ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse) {
        internal volatile bool OriginalOn = true, Ended, Failed, NotCarried;
        internal Action? Again, Fresh;

        public override void Draw() {
            var em = ImGui.GetFontSize();
            var width = 24 * em;
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
            if(NotCarried) {
                ImGui.TextUnformatted("Your Slappy & Grabby settings couldn't be copied.");
                ImGui.Spacing();
                ImGui.TextDisabled("Nothing was changed, and Prim & Proper hasn't started. Starting without them means a new sync key and no pairs. /xllog says what went wrong.");
            } else if(Failed) {
                ImGui.TextUnformatted("Prim & Proper couldn't start.");
                ImGui.TextDisabled("Turn it off and on again in the plugin installer. If that doesn't help, /xllog says why.");
            } else if(OriginalOn) {
                ImGui.TextUnformatted("Slappy & Grabby is on. Turn it off to use Prim & Proper.");
                ImGui.Spacing();
                ImGui.TextDisabled("Only one of the two can run: they use the same commands and the same sync key. Your pairs and settings are carried over the first time, and pairs who use Slappy & Grabby still see you.");
                if(Ended) {
                    ImGui.Spacing();
                    ImGui.TextDisabled("Keeping Slappy & Grabby on instead? If /slappy does nothing, turn it off and on once: Prim & Proper still had the command when it started.");
                }
            } else if(Ended) {
                ImGui.TextUnformatted("Turn Prim & Proper off and on again in the plugin installer to start it.");
                ImGui.Spacing();
                ImGui.TextDisabled("It stopped because Slappy & Grabby was turned on while it was running.");
            } else ImGui.TextUnformatted("Starting...");
            ImGui.PopTextWrapPos();
            ImGui.Spacing();
            if(NotCarried) {
                if(GrabbySlappy.Look.ToolButton("Try again", FontAwesomeIcon.Redo, width, GrabbySlappy.Look.Accent)) Again?.Invoke();
                if(GrabbySlappy.Look.ToolButton("Start without them", FontAwesomeIcon.File, width, GrabbySlappy.Look.Accent)) Fresh?.Invoke();
            } else if(!Failed && OriginalOn && GrabbySlappy.Look.ToolButton("Turn off Slappy & Grabby", FontAwesomeIcon.PowerOff, width, GrabbySlappy.Look.Accent))
                Services.Commands.ProcessCommand($"/xldisableplugin \"{PluginInfo.OriginalName}\"");
            else if((Failed || !OriginalOn && Ended) && GrabbySlappy.Look.ToolButton("Open the plugin installer", FontAwesomeIcon.Plug, width, GrabbySlappy.Look.Accent))
                Interface.OpenPluginInstallerTo(PluginInstallerOpenKind.InstalledPlugins, PluginInfo.PluginName);
        }
    }
}

/// <summary>The first time, with the original's settings there: this one's made from them - the sync key and the pairs above all, or you'd be a stranger to
/// everybody. The original's own are only read.</summary>
internal static class CarryOver {
    internal sealed class Trouble(Exception why) : Exception("Slappy & Grabby's settings couldn't be copied.", why);

    internal static bool Done { get; private set; }

    internal static void Once() {
        try {
            var mine = Interface.ConfigFile.FullName;
            var folder = Path.GetDirectoryName(mine)!;
            var theirs = Path.Combine(folder, Entry.OriginalInternalName + ".json");
            if(File.Exists(mine) || !File.Exists(theirs)) return;
            // (what this one hasn't got is left behind by being read into its own)
            var settings = JsonConvert.DeserializeObject<Settings>(File.ReadAllText(theirs), SettingsStore.Reads);
            if(settings == null) return;
            settings.IntroSeen = false;
            Fits(settings);
            var from = Path.Combine(folder, Entry.OriginalInternalName);
            var to = Interface.GetPluginConfigDirectory();
            Copy(Path.Combine(from, "sync"), Path.Combine(to, "sync"), link: false);
            Copy(Path.Combine(from, "Poses"), Path.Combine(to, "Poses"), link: false);
            Copy(Path.Combine(from, "rpprops"), Path.Combine(to, "rpprops"), link: true);   // (a few hundred MB: the same files on the disk, not a second time)
            SettingsStore.Write(mine, SettingsStore.TextOf(settings));   // (last: anything wrong before, and it's all tried again next time)
            Done = true;
        } catch(Exception ex) { throw new Trouble(ex); }
    }

    /// <summary>The Quick Bar's buttons for what this one hasn't got: off it.</summary>
    internal static void Fits(Settings settings) {
        if(settings.QuickBar?.Slots is { } slots)
            for(var i = 0; i < slots.Length; i++)
                if(slots[i] is "main:hold" or "main:carry" or "main:tail" or "main:kiss" or "main:hug" or "main:leash" or "main:balloon") slots[i] = null;
    }

    private static void Copy(string from, string to, bool link) {
        if(!Directory.Exists(from)) return;
        foreach(var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories)) {
            var goes = Path.Combine(to, Path.GetRelativePath(from, file));
            if(File.Exists(goes)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(goes)!);
            if(link && CreateHardLinkW(goes, file, 0)) continue;
            try { File.Copy(file, goes); } catch(IOException) when(link) { }   // (one missing: downloaded again)
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLinkW(string made, string existing, nint security);
}
