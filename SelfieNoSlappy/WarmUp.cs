using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;

namespace PhoneSelfie;

/// <summary>What the first photo would have to wait for, done ahead on one quiet thread as the plugin loads: its code compiled (.NET does that the first
/// time a method's run, otherwise), the places in the game looked for, the list of expressions read. Nothing waits for it: asked for sooner, each is
/// done right then, as it would have been.</summary>
internal static class WarmUp {
    internal static void Start(params (string Name, Action Work)[] ahead) => Background.Quietly("warm-up", stopping => {
        Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
        var from = Environment.TickCount64;
        var compiled = Compile(stopping);
        foreach(var (name, work) in ahead) {
            if(stopping.IsCancellationRequested) return;
            try { work(); } catch(Exception ex) { Log.Warning($"[warm] {name} left for later: {ex.Message}"); }
        }
        Log.Information($"[warm] {compiled} methods ready, {Environment.TickCount64 - from} ms on a thread of its own");
    });

    internal static int Compile(CancellationToken stopping) {
        const BindingFlags all = BindingFlags.DeclaredOnly | BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var done = 0;
        foreach(var type in typeof(WarmUp).Assembly.GetTypes()) {
            if(type.ContainsGenericParameters) continue;
            foreach(var method in type.GetMethods(all)) One(method);
            foreach(var made in type.GetConstructors(all)) One(made);
        }
        return done;

        void One(MethodBase method) {
            if(stopping.IsCancellationRequested || method.IsAbstract || method.ContainsGenericParameters || (method.Attributes & MethodAttributes.PinvokeImpl) != 0) return;
            try { RuntimeHelpers.PrepareMethod(method.MethodHandle); } catch(Exception) { return; }   // (left for its first use)
            // (a breath now and then: a core is the game's too)
            if(++done % 200 == 0) stopping.WaitHandle.WaitOne(5);
        }
    }
}
