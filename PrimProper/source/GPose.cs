using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;
using GameObjectStruct = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace GrabbySlappy;

internal sealed partial class Holds {
    private readonly Dictionary<nint, HandSlots> gposeHands = ByAddress.Map<HandSlots>();   // (the others' grabs, kept while you work on someone else)
    internal View<nint, HandSlots> Others => new(gposeHands);
    internal void ClearOthers() => gposeHands.Clear();

    internal void LeaveTarget(nint was) {
        var hands = ActingNow.Hands;
        if(was != 0 && (hands[0] != null || hands[1] != null)) gposeHands[was] = hands.Copy();
        else if(was != 0) gposeHands.Remove(was);
    }

    internal void TakeTarget(nint now) {
        var hands = ActingNow.Hands;
        if(now != 0 && gposeHands.Remove(now, out var theirs)) hands.CopyFrom(theirs);
        else hands.Clear();
    }
}

/// <summary>In and out of GPose: which actors there are your pairs', whose signs and props yours are (your GPose target's), and everyone's legs as they were.</summary>
internal sealed partial class GposeSession(SettingsStore store, ActorSettings actorSettings, OwnObjects ownObjects, StandIns standIns, Companions companions, Pairs pairs,
    Holds holds, Stances stances, StandingBody standing, Grabbing grabbing, Action save) {
    private static nint gposePuppet;                                // (who your hands are, in GPose: 0 - your GPose copy)
    internal static bool GposePuppetOn => gposePuppet != 0 && Moment.GPosing;   // (GPose: someone targeted is "you" there)
    private bool wasGposing;
    internal static nint Puppet => gposePuppet;
    internal bool WasGposing => wasGposing;

    private double gposePairsAt = -10;

    /// <summary>(GPose, now and then) which actors there are your pairs'.</summary>
    internal void GposePairsFind() {
        var now = clock.Elapsed.TotalSeconds;
        if(now - gposePairsAt < 0.5) return;
        gposePairsAt = now;
        var around = new List<(Dalamud.Game.ClientState.Objects.Types.IGameObject Who, RemotePlayer Remote)>();
        foreach(var remote in pairs.All)
            if(remote.Owner != 0 && Presence.At(companions.PairOfCopy(remote.Owner) is var real and not 0 ? real : remote.Owner) is { } who) around.Add((who, remote));
        var found = new Dictionary<nint, RemotePlayer>();
        var mine = around.Count > 0 ? actorSettings.GposeSelfCopy()?.Address ?? 0 : 0;
        if(around.Count > 0)
            foreach(var obj in Objects) {
                if(obj.ObjectIndex < 200 || obj is not Dalamud.Game.ClientState.Objects.Types.ICharacter || obj.Address == mine) continue;
                foreach(var (who, remote) in around) if(Presence.IsCopyOf(obj, who)) { found[obj.Address] = remote; break; }
            }
        actorSettings.PairsFound(found);
    }

    /// <summary>(Every frame, UI) in and out of GPose: the actors' settings.</summary>
    internal void UpdateGposeProfiles() {
        var posing = Moment.GPosing;
        if(posing != actorSettings.WasPosing) {
            if(posing) actorSettings.Enter();
        }
        actorSettings.Update(posing);
        if(posing) GposePairsFind();
        else if(actorSettings.WasPosing || actorSettings.HasSnapshot) actorSettings.Leave(save);
    }

    /// <summary>(Every frame, UI.) In and out of GPose; whose hands yours are.</summary>
    internal void GposeTick() {
        var gposing = Moment.GPosing;
        GposeStanceTick();   // (everyone's legs as they were, onto their actors there - GposeStance.cs)
        if(gposing != wasGposing) {
            wasGposing = gposing;
            if(gposing) GposeEnter();
            else GposeLeave();
        }
        if(!gposing) return;
        actorSettings.FollowGposeTarget();   // (whose settings are edited: the actor targeted - whichever window's open)
        actorSettings.GposeSelfMirror(store.Changes);
        GposeTargetTick();
    }

    private void GposeEnter() => grabbing.GposeSaveElbows();

    private void GposeLeave() {
        gposePuppet = 0;
        holds.ClearOthers();
        holds.ActingNow.Hands.Clear();
        grabbing.GposeGiveElbowsBack();
    }

    private void GposeTargetTick() {
        // (your GPose target, if it's someone - else your own GPose copy. Never a stand-in of ours, picked in another plugin's
        // list: as "you" it got liquids of its own and yours were let go of, over and over - the next one made in its slot
        // was the target again)
        nint want = 0;
        if(Targets.GPoseTarget is ICharacter target && target.ObjectIndex >= 200 && !standIns.IsOne(target.Address) && !ownObjects.ObjectGoing(target.Address)) want = target.Address;
        if(want == gposePuppet) return;
        var was = SelfActor()?.Address ?? 0;
        holds.LeaveTarget(was);
        gposePuppet = want;
        var now = SelfActor()?.Address ?? 0;
        holds.TakeTarget(now);
        Log.Trace("gpose", $"your hands are {(now == 0 ? "nobody's" : pairs.NameOf(now))} now");
    }

    /// <summary>The GPose actor standing in for this character - 0: none.</summary>
    internal static nint GposeCopyOf(nint actor) {
        if(Presence.At(actor) is not { } who) return 0;
        return who.ObjectIndex >= 200 ? actor : Presence.CopyOf(who)?.Address ?? 0;
    }
}

// The pose as it's drawn at the end of a frame (everything we did in it), every skeleton's bones by
// name in model space - as Brio's .pose files have them
internal sealed class PoseExport() {

    internal static string PosesFolder => System.IO.Path.Combine(Interface.GetPluginConfigDirectory(), "Poses");

    private static string F3(Vector3 v) => FormattableString.Invariant($"{v.X}, {v.Y}, {v.Z}");
    private static string Q4(Quaternion q) => FormattableString.Invariant($"{q.X}, {q.Y}, {q.Z}, {q.W}");
    internal static string BoneJson(Vector3 at, Quaternion turn, Vector3 scale) =>
        $"{{\"Position\":\"{F3(at)}\",\"Rotation\":\"{Q4(turn)}\",\"Scale\":\"{F3(scale)}\"}}";
}
