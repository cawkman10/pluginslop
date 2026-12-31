using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace PhoneSelfie;

/// <summary>All that's worked on off the game's thread: begun here and nowhere else (tests/Structure), kept while it runs, what it throws said once a
/// name. Unloading, nothing new begins, what runs is told to stop, and waited for in one place (Unload.cs): none of ours is left running in code
/// that's gone. What waits for the game's thread, or for a frame, waits with the token: while it's unloading neither comes. No game in here
/// (tests/Background).</summary>
internal static class Background {
    private static readonly CancellationTokenSource stop = new();
    // (what's running, its name, and when it's over with: what it threw said too. Also the lock)
    private static readonly Dictionary<Task, (string Name, Task Over)> going = new();
    // (what queued itself, by its name: how many of it)
    private static readonly Dictionary<string, int> entered = new();
    private static readonly HashSet<string> failedOnce = new();
    private static bool closed;

    /// <summary>Told what a piece of work threw: its name, and what. Any thread.</summary>
    internal static Action<string, Exception>? Failed { get; set; }
    /// <summary>For what's running: unloading has begun.</summary>
    internal static CancellationToken Stopping => stop.Token;
    /// <summary>On a quiet thread of its own.</summary>
    internal static Task Quietly(string name, Action<CancellationToken> work) => Begin(name, () => { work(Stopping); return Task.FromResult(true); }, null, false, alone: true);
    internal static Task Surely(string name, Func<Task> work) => Begin(name, async () => { await work().ConfigureAwait(false); return true; }, null, true);

    private static Task<T> Begin<T>(string name, Func<Task<T>> work, Task? after, bool surely, bool alone = false) {
        lock(going) {
            if(closed && !surely) return Task.FromCanceled<T>(new CancellationToken(true));
            var task = alone ? Task.Factory.StartNew(() => work().GetAwaiter().GetResult(), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default) : Task.Run(async () => {
                // (on a thread of its own then: whoever waits for the one before isn't kept waiting by this one)
                if(after != null) await after.ContinueWith(_ => { }, TaskScheduler.Default).ConfigureAwait(false);
                if(!surely) Stopping.ThrowIfCancellationRequested();
                return await work().ConfigureAwait(false);
            });
            going[task] = (name, task.ContinueWith(Over, TaskScheduler.Default));
            return task;
        }
    }

    private static void Over(Task task) {
        string name;
        bool first;
        lock(going) {
            name = going[task].Name;
            first = task.Exception != null && failedOnce.Add(name);
        }
        try { if(first) Failed?.Invoke(name, task.Exception!.GetBaseException()); }
        finally { lock(going) going.Remove(task); }
    }

    /// <summary>Unloading: nothing new from here on but what's done surely, and what's running is told to stop.</summary>
    internal static void Close() {
        lock(going) closed = true;
        stop.Cancel();
    }

    /// <summary>Waits till all of it has ended, no longer than this. Who's still at it then: none, as it should be.</summary>
    internal static string[] Left(TimeSpan most) {
        for(var till = Environment.TickCount64 + (long)most.TotalMilliseconds;;) {
            Task[] over;
            lock(going) {
                over = going.Values.Select(one => one.Over).ToArray();
                if(over.Length == 0) {
                    if(entered.Count == 0) return [];
                    if(till - Environment.TickCount64 is > 0 and var rest) { Monitor.Wait(going, (int)rest); continue; }
                    return Names();
                }
            }
            if(Task.WaitAll(over, (int)Math.Max(0, till - Environment.TickCount64))) continue;   // (what's done surely may have come up meanwhile)
            lock(going) return Names();
        }
    }

    private static string[] Names() => going.Values.Select(one => one.Name).Concat(entered.Keys).Distinct().ToArray();
}
