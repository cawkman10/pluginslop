using System.Collections.Generic;
using System.Linq;
using System;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

public sealed partial class Plugin {
    private FrameLists MakeFrameLists(System.Collections.Concurrent.ConcurrentQueue<Action> slapsFelt, DrawnDeltas drawnDeltas, Action propsToCome) {
        // (what's set on a thread while someone else's hands are worked on: nobody's - one that threw may have left it)
        Action clear = Acting.Scope.Clear;
        Action<string, Action> timed = frameWatch.RunStep, drawn = frameWatch.RunUiStep;
        Action<string, Exception> say = (line, ex) => Log.Error(ex, $"{PluginInfo.PluginName}: {new OurText(line)}.");
        FrameSteps List(CrashNote.Phase phase, bool rests, params FrameSteps.Step[] steps) => new(phase, rests, clear, phase == CrashNote.Phase.Ui ? drawn : timed, say, null, steps) { Begins = phase == CrashNote.Phase.Ui ? frameWatch.UiListBegins : frameWatch.ListBegins, Done = phase == CrashNote.Phase.Ui ? UiTidy.Drawn : static () => Touches, Timed = phase == CrashNote.Phase.Ui, Did = phase == CrashNote.Phase.Ui ? UiTidy.Seen : null };
        Func<bool> playing = () => !keys.Typing && GameInFront();
        var heldWindows = frames.Windows = new HeldWindows(windows, () => keys.Capturing != 0);
        frames.KeyDown = keys.AnyDown;
        Action drawWindows = () => { var skin = Look.Skin.Push(); try { windows.Draw(); } finally { skin.Pop(); } };
        frames.Show = () => { if(!GameGui.GameUiHidden && frames.WindowsOpen()) heldWindows.Draw(drawWindows); };
        var heldBubbles = new HeldWindows(() => 1ul << 32 | (uint)HashCode.Combine(props.Count, propBubbles.Count, UiScale));
        var heldBar = new HeldWindows(() => 1ul << 32 | (uint)HashCode.Combine(quickBar.Draft != null, UiScale));
        Action rpProps = () => { propWords.UpdateRpPairs(); propDoings.RpLetUp(); propsFrame.Update(); };
        var held = new HeldStandIns();   // (whose phone or stick is in a hand this frame)
        var quiet = new Quiet(config, pairs, phone, fight, leans, props, holds, crouching, tipsiness, pairEmotes, touches) { Together = () => heldHands.Any || carrying.Any || following.Together || leading.Any || minions.Any };
        // (what a part goes by to be left out while there's nothing for it to do: FrameSteps.cs, Quiet.cs)
        Func<bool> never = () => quiet.Gpose, posing = () => Posing || quiet.Gpose, someProps = () => quiet.Props, someGames = () => quiet.Props || games.Owes.Any || games.Around.Floors.Any, somePhone = () => quiet.Phones || phoneBodies.Holders.Count > 0,
            someBody = () => quiet.Bodies || standing.Any || passedOut.Any, someHands = () => quiet.Hands || quiet.Swings || interaction.OverlayUp || grabbing.AnySwung, someFight = () => quiet.Fights || consents.FightAsked;
        var phoneWas = true;
        // (each worked out some thirty times a second and carried on in between, but where something needs every frame: Between.cs)
        frames.Bones = new Between(() => !(quiet.Gpose || quiet.Fights || quiet.Hands || quiet.Moves || phone.IsOut || standing.Any || passedOut.Any || interaction.OverlayUp || handleGhost.Lit || HiddenHead.Any || quiet.Signs && pairEmotes.CurrentDuo != null || carrying.Any && !carrying.Steady ||
            props.Games.Any() || games.HasYou || games.Around.Floors.Any || walker.HasYou && !(carrying.Any || heldHands.With.Count > 0) || standIns.Count > 0 || mouseOwner.Dragging != null || !config.Enabled), () => quiet.Dangles, () => touches.Any && !touches.Rests || carrying.Any && !carrying.Rests, looseModels.Shown, (what, ex) => Log.Error(ex, $"{PluginInfo.PluginName}: {what} failed - worked out in every frame from now on."));
        frames.Calm = () => quiet.All && !quiet.Walks && !faces.Any && !signs.Any && !standing.Any && !passedOut.Any && !walker.HasYou && !games.HasYou && !interaction.OverlayUp && !handleGhost.Lit && !mouseOwner.KeepsClicks && !mouseOwner.BlocksGrab && mouseOwner.Dragging == null &&
            !HiddenHead.Any && !soundPlayer.Any && standIns.Count == 0 && !heldFaces.Any && keys.Capturing == 0 && !consents.FightAsked && !phoneWas && config.IdleFace == 0 && signSelection.Mine.Kind == Gesture.None;
        frames.Around = play => {
            weaponFollow.Note();
            play();
            weaponFollow.Follow();
            looseModels.LooseUnposed();
            propsFrame.InBetween();
            if(drool.Any) drool.Step();
            if(minions.Any) minions.Place();
        };
        var doings = new Doings(names, holds, phone, fight, pairs.All);
        return new FrameLists(
            // (before the game's own update)
            Tick: List(CrashNote.Phase.Tick, false,
                new("stand-in kinds", standIns.KindsBack, busy: () => standIns.Count > 0),   // (first: before the game's own update - StandIns.cs)
                new("loose models", looseModels.UpdateLoose, busy: someProps),   // (the props' models: LooseModels.cs)
                new("phone mouse", () => { phoneMouse.On(); phoneMouse.ClicksForUs(mouseOwner.KeepsClicks); phoneMouse.HandOver(); }, busy: () => phoneWas || phone.IsOut || mouseOwner.KeepsClicks || interaction.OverlayUp || quiet.Bodies || crouchFrame.Held),           // (the selfie's right mouse button kept from the game: put on from the window's own thread)
                new("passed out keys", () => passedOut.KeysTick(playing), passedOut.KeysFailed, busy: someBody),   // (out: they don't walk off in their sleep - RpPassOut.cs)
                new("game keys", games.Tick, busy: someGames),                // (sat at a table, in a kart: Space, E and Q are the game's - GameHub.cs)
                new("fight keys", fight.FightKeysTick, busy: someFight),            // (a fight's keys: read, and kept from the game, before it reads them)
                new("photo key", photoKey.Tick, busy: () => phone.IsOut),             // (the phone out: Space held - PhotoKey.cs)
                new("combo keys", keys.ComboKeysTick) { Always = true },       // (a key combo held: its key kept from the game - KeyCombos.cs)
                new("bone updates a frame", frameWatch.CheckBoneUpdatesPerFrame),
                new("skin paths", () => { if(WorldSteady()) { ResolveSkinPaths(); } }, busy: never),
                new("ask sync plugins", () => autoPairs.AskSyncPlugins(serverLink.Active), autoPairs.ForgetSyncPlugins, busy: never),
                new("save settings", () => store.Tick(clock.Elapsed.TotalSeconds), busy: never)),   // (on or off - SettingsStore.cs)
            // (the bone update, before the game's own part. "trace: ..." only do something while one's written to the log)
            Bones: List(CrashNote.Phase.Bones, true,
                new("games raised", games.Raise, busy: someGames),            // (first: whoever's been out of the picture, or as small as a kart, where and as big as they are)
                new("weapons", weaponFollow.Note),           // (first: how each sits where the game's put it)
                new("hair start", hairFalls.HairStart, busy: () => Posing || hairFalls.Fallen || quiet.Gpose),      // (first: the hair as the game left it)
                new("frame clock", () => { FrameTime.Next(); placedHands.Tick60(lastDt); quiet.Look(); }),
                new("crouch before hands", crouchFrame.BeforeHands, busy: () => Posing || quiet.Bodies || quiet.Phones || quiet.Hands),
                new("tipsy", standing.PoseBeforeHands, busy: () => someBody() || quiet.Phones),
                new("cards", games.Bodies, busy: someGames),                  // (sat at a card table, a chess board: CardTablesBody.cs)
                new("passed out bodies", passedOut.Pose, busy: someBody),
                new("free elbows", () => grabbing.SwingFreeElbows(ownActors.HandsShown, interaction.OverlayUp, games.Around.HasYou), busy: someHands),   // (before the hands: whatever poses an arm starts from it - FreeElbow.cs)
                new("holds gone", holds.DropGoneHolds, busy: someHands),
                new("arm looks", () => arms.DropArmLooks(config.ClickTime), busy: someHands),
                new("lean ghost", leanPreview.LeanGhost, busy: () => quiet.Bodies || leanPreview.Lit),
                new("hands before", () => {   // (each frame, also while the hands themselves are left out)
                    held.Begin();
                    handFrame.ClearPosed();
                }),
                new("phones", () => phonePoser.ApplyPhones(held), busy: somePhone),
                new("crowd", () => crowdLooks.Apply(phone.IsOut), busy: somePhone),
                new("hands after phones", phonePoser.HandsAfterPhones, busy: somePhone),
                new("signs", signs.ApplySigns, busy: () => quiet.Signs || quiet.Phones || signs.Any || signSelection.Mine.Kind != Gesture.None),                    // (after the phones: face contacts need the final head turn toward the lens)
                new("stand-ins unheld", () => standIns.HideUnheld(held)),
                new("fight: pose", fight.ApplyFight, busy: () => quiet.Fights || quiet.Bodies || Posing),
                new("kiss: pose", kissFrame.Apply, busy: () => Posing || quiet.Bodies || quiet.Phones),
                new("carry: pose", carryPoser.ApplyCarry, carryPoser.ClearCarryPoses, busy: () => scene.Carries.Count > 0 || carryPoser.Posed),
                new("dangle", () => dangles.ApplyDangle(config), busy: () => quiet.Dangles || dangles.Any),
                new("limits", armsHeldBack.Apply, busy: posing),
                new("hit by something", staggers.Apply, busy: () => staggers.Any),
                new("tipsy late", standing.PoseLate, busy: someBody),
                new("minion: hands", minions.Hands, minions.Clear, busy: () => minions.Any),
                new("hands on people", touches.Place, touches.Clear, busy: () => touches.Any),   // (before the arms: where on them, as they're posed by now)
                new("rp props: pose", propsFrame.Pose),
                new("free elbows seen", () => grabbing.SeeFreeElbows(ownActors.HandsShown, interaction.OverlayUp), busy: someHands),
                new("bodies measured", MeasuredBodies.Jiggled, busy: posing),
                new("faces", faceReasons.Apply, busy: () => faces.Any || quiet.Signs || quiet.Bodies || quiet.Props || quiet.Phones || signSelection.Mine.Kind != Gesture.None),
                new("drool", drool.Step, drool.Clear, busy: () => drool.Any),   // (after the faces: off the lip as it's posed)
                new("hair", hairFalls.HairEnd),              // (the heads as posed: their hair hung from them)
                new("throats", propFaces.Throats, busy: someProps),
                new("legs: who to measure", legMeasures.Find, busy: posing),
                new("weapons follow", weaponFollow.Follow),  // (last: the hands, the back, the hips as they've ended up)
                new("minion", minions.Place, minions.Clear, busy: () => minions.Any),   // (after the head and the arms: on them as they've ended up)
                new("games: nothing in hand", games.HideHeld, busy: someGames),
                new("loose models unposed", looseModels.LooseUnposed, busy: someProps),   // (what nobody's put anywhere this frame: not seen - LooseModels.cs)
                new("first person head", povHead.Apply, busy: () => HiddenHead.Any || config.PovHead || quiet.Props),      // (a test: your head shrunk in first person - last, after everything that poses it)
                new("legs measured", legMeasures.Record, busy: posing),          // (the liquids' spots: Customize+ measured against the body as we leave it)
                new("spots used", MeasuredBodies.MeasuredRecordUsed, busy: posing),
                // (last: what's measured above is against the shaft with its spacing on, as the hands had it. Taken off before, it'd count twice)
                new("games: small", games.Shrink, busy: someGames)),          // (whoever's in a kart, for the picture alone: raised again before anything looks at them)
            Drawn: List(CrashNote.Phase.Bones, false,   // Measure the final pose after Customize+ and before removing any actors.
                new("faces as drawn", () => { faces.Record(); PosedBones.Drawn(); }, () => { faces.ForgetDrawn(); PosedBones.ForgetDrawn(); }),
                new("prop hands as drawn", () => { propHands.RecordRpHeads(); propHands.RecordRpHands(); }, busy: someProps),
                new("handle ghost", () => {
                    try { overlay.Follow(); } catch(Exception ex) { Ghosts.OverlayFollowFailed(ex); }
                    handleGhost.RecordHandleGhost();
                }, handleGhost.DropHandleGhost),
                // (the copies / stand-ins let go of: taken away only now - after every plugin's done with this frame's bones.
                // Taken away from the UI before, Customize+ still had them in its list for this frame and read the gone one's
                // skeleton: the game crashed)
                new("deleting objects", ownObjects.DeleteQueuedObjects)),
            UiFirst: List(CrashNote.Phase.Ui, false,
                new("games raised (ui)", games.Raise, busy: someGames),
                new("typing", keys.UpdateTyping) { Always = true },   // (before anything that goes by a key)
                new("frame start", frameStart.Run),
                new("server info bar", serverInfoBar.UpdateServerInfoBar, busy: never),
                new("tidy skins", () => { if(WorldSteady()) { TidySkins(); } else { SkinsBetweenAreas(); ForgetMeasurements(); } }, busy: posing),
                new("measured bodies", UpdateMeasured, MeasuredDrop, busy: posing),   // (off: let go of; before anything that asks for one)
                new("statuses", characterStatus.Tick, busy: never)),   // (on or off: off the name plates with the plugin - CharacterStatus.cs)
            UiTurnOff: List(CrashNote.Phase.Ui, false,
                new("reset character effects", () => interactionStop.ResetCharacterEffects(false)),
                new("turn off", endings.TurnOffEverything)),
            UiOff: List(CrashNote.Phase.Ui, false,
                new("sync while off", () => { if(frames.OffFor < 1.5) serverLink.UpdateSync(); else if(serverLink.Active) serverLink.StopSync(); }),   // (the let go sent first)
                new("gpose settings over", () => { if(!Moment.GPosing) gposeSession.UpdateGposeProfiles(); }, busy: never),   // (turned off in GPose: yours back coming out of it all the same)
                new("legacy movement back", walker.GameSettingsOff, busy: () => frames.OffFor < 1.5)),   // (turned off between areas: put back once you're there)
            UiOn: List(CrashNote.Phase.Ui, false,
                new("sync", () => { serverLink.UpdateSync(); quiet.Look(); }, busy: () => serverLink.Active) { Always = true },   // (in that order: whoever you lead is told which door, then the server that you're somewhere else)
                new("pair emotes", pairEmotes.UpdateDuo, busy: () => quiet.Signs),
                new("floor to copies", companions.CopyFloorToCopies, busy: never),
                new("let go key", letGo.UpdateKey) { Always = true },
                new("hand lock", handModes.UpdateHandLock) { Always = true },
                new("fight", fightWindow.UpdateFight, busy: someFight),
                new("gpose settings", gposeSession.UpdateGposeProfiles, busy: never),
                new("crouch", crouchFrame.Update, busy: () => quiet.Bodies || crouchFrame.Held),
                new("gpose", gposeSession.GposeTick, busy: never),
                // (it failed: nothing of a moment ago goes on steering you / holding your keys)
                new("walk", following.Tick, following.Stop, busy: () => quiet.Props || walker.HasYou || quiet.Walks || !following.Idle) { Always = true },     // (in every frame: whoever leads you is drawn by it)
                new("first person camera", walker.TurnFirstPersonCamera) { Always = true },
                new("target circle", targetCircle.Update, busy: never),
                new("C+ undo (draw)", drawnDeltas.Update),
                new("refresh hands", () => { holds.DropGoneHolds(); }, busy: someHands),
                new("arm body", () => armsAhead.UpdateArmBody(interaction.OverlayUp), busy: () => Between.Solved && (Posing || quiet.Props) || interaction.OverlayUp),
                new("sounds", soundPlayer.Tick, busy: () => soundPlayer.Any || quiet.Props || quiet.Fights || quiet.Bodies),
                new("leash actors", standInsFrame.Update, busy: () => standIns.Any || quiet.Props),
                new("render order", () => renderOrder.KeepRenderOrder(clock.Elapsed.TotalSeconds), busy: never),
                new("held faces", () => heldFaces.Apply(phone.IsOut), busy: () => heldFaces.Any || quiet.Gpose || quiet.Phones),               // (the face poses held - yours and pairs')
                new("phone crowd", () => phoneCrowd.Find(phone.IsOut), busy: somePhone),
                new("standard movement", () => walker.GameSettingsTick((phone.IsOut ? StandardWhy.Phone : 0) | (fight.Active ? StandardWhy.Fight : 0) | following.Why, walker.HasYou || games.HasYou || phone.IsOut || fight.Active || following.Together), busy: () => quiet.Walks || quiet.Phones || quiet.Fights || quiet.Props || walker.HasYou),   // (legacy movement: standard while you fight or have the phone out - StandardMovement.cs. The camera doesn't swing round after you meanwhile - StillCamera.cs)
                new("phone", () => { phone.Update(); phoneWas = phone.IsOut; }, busy: () => phoneWas || phone.IsOut) { Always = true },
                new("game bars", games.Bars, games.Bars, busy: someGames), new("props to come", propsToCome, busy: never),   // (before the props: what's been downloaded is taken in this frame - PropFetch.cs)
                new("rp props", FrameTime.WithBones(rpProps), props.Clear, busy: someProps),
                new("rp tumble", FrameTime.WithBones(throwing.UpdateRpTumble), throwing.RpTumbleClear, busy: () => quiet.Props || throwing.Any),   // (on its own: one bad throw doesn't take everybody's props)
                new("leans and tipsy", () => { touches.Update(); leanFrame.UpdateLeans(games.Around.HasYou); var dt = tipsiness.Update(); standing.Update(); tipsyScreen.Update(dt); ears.Update(dt, config, tipsiness, passedOut, tipsyScreen); }, () => { leans.Clear(); touches.Clear(); tipsiness.Forget(); standing.Clear(); }, busy: someBody),
                new("minions", minions.Update, minions.Clear, busy: () => quiet.Walks || minions.Any),
                new("minion aimed", () => minions.Aims(mouseOwner), busy: () => minions.Aiming) { Always = true },
                new("carry", carrying.Update, carrying.Clear, busy: () => quiet.Walks || carrying.Any),
                new("holding hands", heldHands.Update, heldHands.Clear, busy: () => quiet.Walks || heldHands.Any),
                new("leading", () => leading.Update(lastDt), leading.Clear, busy: () => quiet.Walks || leading.Any) { Always = true },
                new("passed out", FrameTime.WithBones(passedOut.Update), passedOut.Clear, busy: someBody),
                new("sign handles", () => { handleGhost.BeginHandles(); signHandles.Draw();
                    ballGame.RpShoutsDrawn(static () => UiScale, Look.BigText); propHandles.Draw(throwing.RpTossAims(tipsyScreen) || throwing.RpThrowAims(propBubbles.Input, tipsyScreen), rpWindow.IsOpen, placeByGrab.ShownAt);
                    leanHandles.DrawLegHandles(); grabbing.LightHoldElbow(); handleGhost.EndHandles(); }, busy: () => quiet.Props || quiet.Bodies || quiet.Signs || quiet.Hands || signs.Any || Posing || handleGhost.Lit || interaction.OverlayUp || mouseOwner.KeepsClicks || mouseOwner.BlocksGrab),
                new("prop bubbles", () => heldBubbles.Draw(propBubbles.Draw), propBubbles.Clear, busy: () => quiet.Props || propBubbles.Any),
                new("prop offers", propOffers.DrawRpOffers, busy: someProps),
                new("games", games.Draw, busy: someGames),
                new("passed out bubble", new PassedOutBubble(passedOut, mainConfig, Image).Draw, busy: someBody), 
                new("face pose export", facePose.Update),
                new("interaction", () => {
                    handFrame.NoteTarget(Targets.Target != null || Targets.SoftTarget != null);
                    if(!fight.Down && !PassedOut.Me && !mouseOwner.BlocksGrab) interaction.Update();
                    else if(mouseOwner.ByHand) interaction.HandButtons();   // (even over another picker the hand can let go)
                }, grabbing.EndGrab, busy: () => someHands() || quiet.Phones || keys.Down(config.Key) || keys.Down(config.GroupKey) || Dalamud.Bindings.ImGui.ImGui.IsMouseDown(ImGuiMouseButton.Left) || Dalamud.Bindings.ImGui.ImGui.IsMouseDown(ImGuiMouseButton.Right)),
                new("action watch", doings.WatchActions, () => ActionWatch.Now?.Forget(), busy: never),   // (what goes on this frame, for the support log - Doings.cs)
                new("draw skin dots", () => skinDots.DrawSkin(handOverlay)) { Always = true }),
            UiLast: List(CrashNote.Phase.Ui, false,
                // (the game's UI hidden: our windows hidden with it - the grabbing on bodies goes on; open again with the UI)
                new("game menus", () => { if(!GameGui.GameUiHidden) games.Menus(); }, busy: someGames),
                new("windows", () => { frames.ShownByList = true; frames.Show(); }) { Always = true },
                new("quick bar", () => { if(quickBar.Shown()) heldBar.Draw(quickBarView.Draw); else quickBarView.Draw(); }) { Always = true },   // (after the windows: something dragged from one is let go on it)
                new("consent notifications", () => consents.CloseConsentToasts()),
                new("phone screen", phoneToolbar.Draw, phone.PutAway, busy: () => phoneWas || phone.IsOut) { Always = true }));
    }
}
