using System;
using static GrabbySlappy.Endings;
using static GrabbySlappy.LeftWhy;

namespace GrabbySlappy;

// Everything let go of: unloaded, turned off, logged out. How it's run: Endings.cs.
public sealed partial class Plugin {
    public void Dispose() {
        using var noted = CrashNote.Now?.During(CrashNote.Phase.Unload);
        endings.StopAll(Unloaded);
    }

    /// <summary>What there is to stop: a part has one place, and says at which of the three it ends - something new goes in here once.
    /// The order is held by tests/StopAll/order.txt.</summary>
    private Stop[] Stops(LeftWhy why) => new Stop[] {
        // ---- nothing new begun, and what's in the middle of something done with
        new("warm up", warmUp.Stop, Unloaded),
        new("drawing in the picture", () => picture.TurnOff("it's being unloaded."), Unloaded),   // (the windows and the tick still run for a while: no graphics hooks made any more)
        new("hooks made", GameHooks.Close, Unloaded),   // (the same: none anew, none back after it's been taken off)
        new("background work stopped", Background.Close, Unloaded),   // (none begun any more but what has to be done; waited for near the end, all of it at once)
        new("ears given back", ears.GiveBack, Unloaded, TurnedOff, LoggedOut),   // (what's heard fades back to how it is: RpEars.cs)
        new("measuring", perf.Stop, Unloaded),
        new("unsaved options", () => { optionsWindow.FlushChanges(); }, Unloaded),
        new("objects at once", ownObjects.AllGo, Unloaded),   // (our objects go at once, not queued for a bone update that won't come)
        new("loose models", () => propModels.End(phoneLight.Lit, phoneLight.Off), Unloaded),   // (while the game's thread still runs ours. The phone's light too)
        new("bone update", renderOrder.UnhookRender, Unloaded),
        new("picture hooks", overlay.Dispose, Unloaded),
        new("picture's frames", () => Interface.UiBuilder.Draw -= overlay.FrameOver, Unloaded),   // (these two after the hook: the last frame has to end)
        new("picture resized", () => Interface.UiBuilder.ResizeBuffers -= overlay.Resizing, Unloaded),

        // ---- your own look and speed, what's asked and said
        new("permissions window", () => pairPermissions.IsOpen = false, LoggedOut),
        new("pair voices", soundPlayer.Clear, LoggedOut),
        new("first person head", povHead.Back, Unloaded),   // (your head, shrunk in first person: as it was)
        new("character effects", () => interactionStop.ResetCharacterEffects(true), Unloaded, LoggedOut),   // (turned off: a step of its own, with what's to be kept kept - Frame.cs)
        new("consent notifications", () => consents.CloseConsentToasts(true), Unloaded, LoggedOut),

        // ---- everyone and everything let go of (the pairs told)
        new("let go", () => letGo.Now(why == LoggedOut ? "logged out" : "plugin turned off"), TurnedOff, LoggedOut),
        new("walking together", () => { leading.Clear(); following.Stop(); heldHands.Clear(); carrying.Clear(); minions.Clear(); }, Unloaded, TurnedOff, LoggedOut),   // (everybody drawn where they stand, your keys yours)
        new("consents", () => { consents.ConsentsForget(); refusals.Clear(); }, Unloaded, TurnedOff, LoggedOut),   // (every "once", and what's kept of it: ConsentRules.cs)
        new("games", games.Off, Unloaded, TurnedOff, LoggedOut),   // (before the props go: everybody up, the cameras and the game's bars back - GameHub.cs)
        new("seat emotes", games.Around.Seats.Emotes.Dispose, Unloaded),
        new("seat gazes", games.Around.Seats.Gaze.Dispose, Unloaded),
        new("props", props.Clear, Unloaded, TurnedOff),
        new("drool", drool.Clear, Unloaded, TurnedOff, LoggedOut),
        new("passed out", passedOut.Clear, Unloaded, TurnedOff, LoggedOut),   // (nothing's refused for it any more either)
        new("fight", fight.Stop, TurnedOff),   // (knocked out too: nothing gets you up while it's off)

        // ---- the hooks and handlers
        new("penumbra listener", PluginStarts.Unlisten, Unloaded),
        new("walk hook", walker.StopHook, Unloaded),
        new("phone collision", phoneCollision.Off, Unloaded),
        new("phone camera hook", phoneCamera.Off, Unloaded),
        new("flip camera hook", phoneFlipCamera.Off, Unloaded),
        new("phone snap", phoneSnap.Off, Unloaded),
        new("phone mouse", phoneMouse.Off, Unloaded),
        new("drawing", () => Interface.UiBuilder.Draw -= frames.OnDraw, Unloaded),
        new("fonts", SharpFonts.Stop, Unloaded),
        new("tick", () => Framework.Update -= frames.OnFrameworkUpdate, Unloaded),
        new("measured bodies", MeasuredDrop, Unloaded),   // (APE measures them on a thread of its own, that waits 2 s for the next one: told to end. After the windows, which would begin another)
        new("pair menu", () => ContextMenu.OnMenuOpened -= pairPermissions.OnPairMenuOpened, Unloaded),
        new("logout listener", () => Client.Logout -= endings.OnLogout, Unloaded),
        new("server info bar", serverInfoBar.RemoveServerInfoBar, Unloaded),

        // ---- what's given back bit by bit, every frame, while it's on: all of it now
        new("phone", phone.PutAway, Unloaded, TurnedOff, LoggedOut),
        new("camera zoom", cameraZoom.LetGo, Unloaded, TurnedOff),   // (as it was. The phone never has the camera with this held: it lets it go first - Phone.cs)
        new("faces", heldFaces.Release, Unloaded, TurnedOff),
        new("commands", SlashCommands.Unlisten, Unloaded),
        new("main button", () => Interface.UiBuilder.OpenMainUi -= settingsWindow.Open, Unloaded),
        new("settings button", () => Interface.UiBuilder.OpenConfigUi -= settingsWindow.Open, Unloaded),
        new("counts", () => { knownCodes.SaveKnownCodes(true, true); }, Unloaded),
        new("legacy movement", walker.GameSettingsBack, Unloaded, TurnedOff),
        new("walking", walker.RestoreWalkToggle, Unloaded, TurnedOff),   // (your walk / run as it was)
        new("settings store", () => store.Stop(), Unloaded),   // (what these changed too: written. Whatever's saved after it: at once)
        new("statuses", characterStatus.Stop, Unloaded),   // (off the name plates)
        new("name plates hidden", hiddenNamePlates.StopWriting, Unloaded),
        new("name plate parts hidden", hiddenNamePlates.StopHidingNodes, Unloaded),
        new("target arrow listener", targetCircle.StopListening, Unloaded),
        new("target circle", targetCircle.RestoreCircle, Unloaded, TurnedOff),
        new("target arrow", targetCircle.RestoreArrow, Unloaded, TurnedOff),
        new("sync", serverLink.StopSync, Unloaded),   // (turned off: 1.5 s later, the let go sent first - Frame.cs)
        new("led and copies", () => {
            standIns.KindsBack();   // (the game takes them away by their kind)
            ownObjects.LetGoOfAll();
        }, Unloaded),
        new("floated off", companions.BringBackFloatedOff, Unloaded, TurnedOff),
        new("crouch wheel", () => { phoneMouse.WheelForCrouch(false); crouching.Over(); }, TurnedOff),   // (standing, in GPose too: CrouchFrame doesn't run while it's off)
        new("sounds", sounds.Stop, Unloaded),   // (waited for with the rest, below)

        // ---- what's remembered of who was there, and what's ours in the world
        new("hands", () => holds.ClearHands(hands), LoggedOut),
        new("hands on people", touches.Clear, Unloaded, TurnedOff, LoggedOut),
        new("tipsy", () => { tipsiness.Clear(); standing.Clear(); }, LoggedOut),
        new("partners", holds.ClearPartners, LoggedOut),
        new("gpose hands", holds.ClearOthers, LoggedOut),
        // (the listener stays on - it's never started again on login; what it learned about this character goes)
        new("scene", () => { scene.Over(); }, TurnedOff, LoggedOut),   // (nor taken into GPose, if it's only turned on again in there)
        new("kneels", () => stances.KissStancesLetGo(why), TurnedOff, LoggedOut),
        // (nothing looks after them while it's off: the game may take them, and what's then in their slots isn't ours)
        new("leash objects", standIns.RemoveAll, Unloaded, TurnedOff, LoggedOut),
        new("loose bodies", LooseModels.LooseBodiesGone, Unloaded),
        new("objects still waiting", ownObjects.DeleteQueuedObjects, Unloaded),   // (the bone update's off: they go at once)
        new("pairs' hands", remoteStates.DropAll, LoggedOut),
        // (by address: after logging in again that could be somebody else. What's made with ByAddress goes with "who was there")
        new("gpose settings", () => actorSettings.Edit(0), LoggedOut),   // (nobody's there with settings of their own. Yours from before GPose are kept: put back as it ends)
        new("gpose legs", gposeSession.GposeStanceForget, LoggedOut),
        new("windows", () => windows.RemoveAllWindows(), Unloaded),

        new("action watch", () => ActionWatch.Now?.Forget(), TurnedOff, LoggedOut),

        // ---- last
        new("who was there", () => { if(why != TurnedOff) arms.DropGrasps(); Presence.Leave(why); }, Unloaded, TurnedOff, LoggedOut),   // (logged out: what's kept of them, ByAddress.cs - after the hands on them)
        new("support log's session", () => { if(SupportLog.Now is { } log) log.LoggedOut = true; }, LoggedOut),   // (the next character: another - Doings.cs)
        new("settings written", () => store.Flush(), LoggedOut),
        new("background work", BackgroundEnds, Unloaded),   // (after the last that begins any: files deleted, counts written)
        new("ears", ears.Dispose, Unloaded),   // (after it: the sounds end in the background, and go through them till then)
        new("hooks left", GameHooks.GiveBackLeft, Unloaded),   // (none should be: said if there is one)
        new("support log", SupportSessions.Stop, Unloaded),   // (what failed above is in it)
        new("crash note", CrashNote.Stop, Unloaded),   // (it tells how far unloading got)
    };
}
