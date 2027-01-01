using System;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

/// <summary>What we do in a frame, in order (FrameSteps.cs: each on its own). Its order is held by tests/FrameSteps/order.txt.</summary>
internal sealed record FrameLists(FrameSteps Tick, FrameSteps Bones, FrameSteps Drawn, FrameSteps UiFirst, FrameSteps UiTurnOff, FrameSteps UiOff, FrameSteps UiOn, FrameSteps UiLast) {
    internal const string HandsStep = "hands";
    internal bool HandsRest => Bones.Rests(HandsStep);

    /// <summary>The first runs on the windows' side, spread over frames. (Not turning off: that's done all at once.)</summary>
    internal readonly FirstRuns Firsts = UiFirst.Firsts = UiOn.Firsts = UiLast.Firsts = new FirstRuns();

    /// <summary>The parts of the bone update left out for now after failing again and again. Empty: none.</summary>
    internal string Resting => Bones.Resting.Length == 0 ? string.Empty : string.Join(", ", Bones.Resting);
}

/// <summary>Runs the lists: before the game's own update (OnFrameworkUpdate), on its bone update (OnRender) and as the windows are drawn (OnDraw).
/// They're handed over last of all, once the plugin's whole; until then, and until the code's compiled (Warm.cs), none of ours runs.</summary>
/// <param name="whileOff">Every frame while the plugin's off, before its lists.</param>
internal sealed class Frames(Settings config, WarmUp warmUp, FrameWatch watch, Perf perf, Overlay overlay, RenderOrder renderOrder, Stances stances, Action whileOff) {
    private volatile FrameLists? frameLists;
    internal FrameLists? Lists => frameLists;
    internal void Start(FrameLists lists) => frameLists = lists;

    /// <summary>Our part of the frame can run: the constructor's through, and the code's compiled - or that's taking too long (a very busy start).</summary>
    private bool CodeReady => frameLists != null && warmUp.CodeReady;

    /// <summary>Our windows drawn, or left as they are: a part of the frame (Frame.cs). Before that part first runs - its code's still being compiled, or the
    /// first runs ahead of it are being gone through - they're drawn by themselves: the menu opened right after the start is there right away.</summary>
    internal Action? Show { get; set; }
    internal bool ShownByList { private get; set; }
    private bool earlySaid;
    private void Early() {
        if(ShownByList || frameLists == null || !warmUp.WindowsReady) return;
        try { Show?.Invoke(); } catch(Exception ex) { if(!earlySaid) Log.Error(ex, "the windows couldn't be drawn yet"); earlySaid = true; }
    }

    /// <summary>Hands can be posed: we're on the bone update, and their part of it isn't left out for now.</summary>
    internal bool HandsRunning => renderOrder.Hooked && frameLists?.HandsRest == false;

    private DateTime offAt;   // (when the plugin was turned off - default while it's on)
    /// <summary>How long it's been off (s), while it is.</summary>
    internal double OffFor => (DateTime.UtcNow - offAt).TotalSeconds;

    /// <summary>Something of ours is to be seen though the plugin's off: a window.</summary>
    internal Func<bool> Open { private get; set; } = static () => true;
    private bool open;
    private uint shutFor;
    /// <summary>A window is, or was a frame ago: it's told that it's shut. (None, and there's nothing to be gone through.)</summary>
    internal HeldWindows? Windows { private get; set; }
    internal bool WindowsOpen() {
        var had = open;
        if(!had && ++shutFor % 4 != 0) return false;               // (one that's just been opened's seen a moment later)
        open = Open();
        return open || had;
    }
    private long dozeAt;
    private bool dozes;
    /// <summary>On, and nothing's going on: yours, a pair's, a key held.</summary>
    internal Func<bool> Calm { private get; set; } = static () => false;
    /// <summary>One of your keys is.</summary>
    internal Func<bool> KeyDown { private get; set; } = static () => false;
    private bool drew = true, calm;
    private long awakeAt, tickedAt;
    private bool light;                                            // (the last frame drawn was)
    /// <summary>Told once when the plugin's been off for a moment (true), and when it's on again (false): what the game or Dalamud tells us meanwhile isn't wanted.</summary>
    internal Action<bool>? Rests { private get; set; }
    private bool rests;
    private void Rest(bool now) {
        if(rests == now) return;
        rests = now;
        try { Rests?.Invoke(now); } catch(Exception ex) { Log.Warning(ex, now ? "[off] what's told us couldn't be stopped" : "[off] what's told us couldn't be asked for again"); }
    }
    private const long OffEvery = 250;                              // (ms)
    /// <summary>(As a frame begins.) Off and everything let go of: a look now and then is enough, to be turned on again by - a window that's open is drawn, by itself.
    /// On with nothing going on, nobody posed and nothing drawn: some forty times a second is.</summary>
    private void Doze() {
        if(Windows is { } ours) ours.Every = config.Enabled ? HeldWindows.Often : HeldWindows.Seldom;
        if(config.Enabled) {
            Rest(false);
            var at = System.Diagnostics.Stopwatch.GetTimestamp();
            var frame = Math.Clamp(at - tickedAt, 0, System.Diagnostics.Stopwatch.Frequency / 10);
            tickedAt = at;
            dozes = calm && !drew && !Posing && (at - awakeAt + frame / 2) / (double)System.Diagnostics.Stopwatch.Frequency < .028 && ModsNow() == 0 && !KeyDown();
            // (whether it's calm is seen in the frames it's awake in: what's begun meanwhile is, a moment later)
            if(!dozes) (awakeAt, calm) = (at, Calm() && (Windows != null || !Open()));
            return;
        }
        if(offAt == default || OffFor < 2 || Windows == null && Open() || Windows?.Live == true) { (dozes, dozeAt) = (false, 0); return; }   // (a key being set: with all that goes with it)
        Rest(true);
        var now = Environment.TickCount64;
        dozes = now - dozeAt < OffEvery;
        if(!dozes) dozeAt = now;
    }

    internal void OnFrameworkUpdate(Dalamud.Plugin.Services.IFramework framework) {
        overlay.Ticked();
        if(!CodeReady) return;   // (loading - Warm.cs)
        Doze();
        if(dozes) return;
        using var noted = CrashNote.Now?.During(CrashNote.Phase.Tick);
        if(config.Enabled && warmUp.LibrariesReady) overlay.Ahead();   // (the libraries: what draws there is one of them)
        Presence.Begin("the tick");
        using var tiny = TinyNumbers.Flush();
        using var allUpdate = perf.Time("all: update");
        frameLists!.Tick.Run(light && config.Enabled);   // (there: CodeReady)
    }

    internal void OnDraw() {
        if(!CodeReady) { Early(); return; }                         // (loading: still being compiled - Warm.cs)
        if(dozes && Windows?.Kept() != false) return;               // (dozing: our windows, open, stay as they are; one wants drawing, and all of it's awake - off, only them)
        using var noted = CrashNote.Now?.During(CrashNote.Phase.Ui);
        var from = watch.Begin();
        try { DrawFrame(); } finally { watch.SayFreeze("our drawing", from); }
    }

    private void DrawFrame() {
        using var tiny = TinyNumbers.Flush();
        Presence.Begin("the windows");
        FrameTime.Drawing();
        var lists = frameLists!;   // (there: CodeReady)
        var before = UiTidy.Drawn();
        if(Windows is { } mine) mine.Drew = 0;
        drew = true;                                               // (till it's got through without)
        if(lists.Firsts.Frame() is { } told && LoggingOn) Log.Trace("warm", $"{new OurText(told)}");
        using var allUi = perf.Time("all: ui");
        // (one the bones are only carried on in: what's drawn, no more - nothing's held or pressed, or they'd be worked out)
        // (a key of yours held: every frame. The window that takes the clicks has nothing on it to be seen - left out in some, the mouse was never on it)
        light = config.Enabled ? !Between.Solved && !ImGui.IsAnyMouseDown() && ModsNow() == 0 && !KeyDown() : dozes;
        lists.UiFirst.Run(light);
        // (the plugin turned off: everything lets go, the pairs told - then sync disconnects and nothing more runs)
        if(!config.Enabled && light) { }                            // (all of that's been done: the windows, no more)
        else if(!config.Enabled) {
            whileOff();
            if(offAt == default) {
                offAt = DateTime.UtcNow;
                lists.UiTurnOff.Run();
            }
            lists.UiOff.Run();
        } else {
            offAt = default;
            lists.UiOn.Run(light);
        }
        lists.UiLast.Run(light);
        Early();                                                   // (it hasn't come to them yet)
        Between.Solved = true;                                     // (till the next bone update says else: there may be none)
        drew = UiTidy.Drawn() - before != (Windows?.Drew ?? 0);
    }

    /// <summary>The game's bone update. Nothing of ours gets out of here, and the game's own part runs once whatever happens to ours -
    /// outside every guard: an error of its own (or of another plugin's on it) isn't ours to swallow. The hook's never switched off:
    /// what's let go of is taken away in here (DeleteQueuedObjects).</summary>
    /// <param name="hook">The one this is run by, the same all through: another may be put in front of it meanwhile (RenderOrder.cs).</param>
    internal nint OnRender(GameHook<RenderOrder.RenderDelegate> hook, nint a1, nint a2, nint a3, int a4) {
        if(!CodeReady || dozes || frameLists is not { } lists) return hook.Original!(a1, a2, a3, a4);
        var noted = CrashNote.Now?.During(CrashNote.Phase.Bones);
        BeginBoneUpdate();
        try {
            var from = BonesBefore(lists);
            CrashNote.Now?.Step(CrashNote.Phase.Bones, "the game's own part");   // (other plugins' too)
            var result = hook.Original!(a1, a2, a3, a4);
            BonesAfter(lists, from);
            noted?.Dispose();   // (not after an error: one that gets out of here takes the game down, and the note has to say so)
            return result;
        } finally { EndBoneUpdate(); }
    }

    private (long At, TimeSpan Jit, TimeSpan Pause) BonesBefore(FrameLists lists) {
        (long, TimeSpan, TimeSpan) from = default;
        using var tiny = TinyNumbers.Flush();
        try {
            watch.BoneUpdates++;
            from = watch.Begin();
            renderOrder.LookAtRenderOrder();
            // (the plugin off: no bones touched - a moment after, once everything's let go and whoever knelt is up again)
            var posing = config.Enabled || offAt == default || OffFor < 1.4;
            var plays = posing && Bones?.Plays() == true;
            Presence.BeginPhase(Presence.Posing, look: !plays);
            if(!posing) stances.KissStancesOver();
            if(!WorldSteady()) return from;
            using var allBones = perf.Time("all: bone update");
            if(plays) { BoneGuard.Begin(); try { CarryOn(Bones!); } finally { LookOver(lists); } return from; }
            BoneUpdate();
            LooseModels.LoosePosedNone();
            if(!posing) return from;
            BoneGuard.Begin();
            Bones?.Begin();
            try { lists.Bones.Run(); } finally { LookOver(lists); Bones?.End(); }
        } catch(Exception ex) { lists.Bones.Say("the bone update failed", "bone update", ex); }
        return from;
    }

    /// <summary>Nothing that's no pose gets to be drawn. (Before it's taken down to be carried on.)</summary>
    private static void LookOver(FrameLists lists) {
        if(BoneGuard.End() is { } wrong) lists.Bones.Say($"a pose of ours went wrong and was put back: {wrong}", "bone guard", new InvalidOperationException(wrong));
    }

    /// <summary>Poses carried on between the frames they're worked out in. Null: worked out in every one.</summary>
    internal Between? Bones { private get; set; }
    /// <summary>What goes on in those frames too: weapons with their hands, what's in the air.</summary>
    internal Action<Action>? Around { private get; set; }
    private void CarryOn(Between carried) { if(Around is { } around) around(carried.Play); else carried.Play(); }

    private void BonesAfter(FrameLists lists, (long At, TimeSpan Jit, TimeSpan Pause) from) {
        using var tiny = TinyNumbers.Flush();
        if(Between.Solved) lists.Drawn.Run();
        Bones?.Drawn();
        try { if(from.At != 0) watch.SayFreeze("the bone update (the game's own in it)", from); } catch(Exception) { }
    }
}
