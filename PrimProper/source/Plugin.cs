using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using FFXIVClientStructs.Havok.Animation.Rig;
using SlappyProps;

namespace GrabbySlappy;

/// <summary>All of it, while it runs: made and ended by Entry.cs.</summary>
public sealed partial class Plugin : IDisposable {
    private readonly SettingsStore store;
    private readonly DevKey devKey;
    private readonly Keys keys;
    private readonly Holds holds;
    private HandSlots hands => holds.ActingNow.Hands;
    private readonly HandModes handModes;
    private readonly LetGoOfAll letGo;
    private readonly HandDemo handDemo = new();
    private readonly KeyConditions keyConditions;
    internal Settings config => store.Mine;
    private Settings mainConfig => store.Mine;   // (yours, always)
    private readonly WindowSystem windows = new("GrabbySlappy");
    private readonly Perf perf;
    private readonly WarmUp warmUp;
    private readonly FrameWatch frameWatch;
    private readonly Frames frames;
    private readonly Endings endings;
    private readonly FrameStart frameStart;
    // Whether anything may be drawn in the game's picture, and what went wrong with it (OverlayGate.cs). And all that's drawn there (Overlay.cs).
    private readonly OverlayGate picture = new();
    private readonly Overlay overlay;
    internal GhostPicture Ghosts { get; }
    private readonly SettingsWindow settingsWindow;
    private readonly OptionsWindow optionsWindow;
    private readonly PluginLinks pluginLinks = new();
    private readonly DangleWindow dangleWindow;
    private readonly IntroWindow introWindow;
    private readonly ServerInfoBar serverInfoBar;
    internal readonly CharacterStatus characterStatus;
    private readonly HiddenNamePlates hiddenNamePlates;
    private readonly TargetCircle targetCircle;
    private readonly PairEmotes pairEmotes;
    private readonly SignSelection signSelection;
    private readonly SignEdits signEdits;
    private readonly Signs signs;
    private readonly SignsWindow signsWindow;
    private readonly SignHandles signHandles;
    private readonly Fight fight;
    private readonly FightWindow fightWindow;
    internal readonly Scene scene;
    private readonly ActorSettings actorSettings;
    private readonly Actors ownActors;

    private readonly Names names;
    private readonly Consents consents;
    private readonly Refusals refusals;
    private readonly PeopleHands touches;
    private readonly TouchPicker touchPicker;
    private readonly SkinNow skinNow;
    private readonly Arms arms;
    private readonly ArmsAhead armsAhead;
    private readonly FreeArms freeArms;
    private readonly HandFrame handFrame;
    private readonly HandOverlay handOverlay;
    private readonly HandPoser handPoser;   // (the hands you see; the ghost of the one under the mouse)
    private readonly PlacedHands placedHands;
    private readonly RenderOrder renderOrder;
    private readonly Ears ears = new(() => System.IO.Path.Combine(Interface.AssemblyLocation.DirectoryName ?? ".", "SlappyEars.dll"));
    private readonly SoundEngine sounds;
    private readonly AutoPairs autoPairs;
    internal readonly Pairs pairs;
    private readonly PairRoster pairRoster;
    private readonly StateIn stateIn;
    private readonly StateOut stateOut;
    private readonly RemoteStates remoteStates;
    private readonly RemoteHands remoteHands;
    private readonly PairList pairList;
    private readonly KnownCodes knownCodes;
    private readonly ServerLink serverLink;
    private readonly OnlineCount onlineCount;
    private readonly PairSounds pairSounds;
    private readonly PairPermissionsWindow pairPermissions;
    private readonly PairListView pairListView;
    private readonly SyncToolbar syncToolbar;
    private readonly InteractionStop interactionStop;
    private readonly Sounds soundPlayer;
    private readonly OwnObjects ownObjects;
    private readonly Companions companions;
    private readonly KissBones kissBones;
    internal readonly Kissing kissing;
    private readonly KissFrame kissFrame;
    private readonly Drool drool;
    private readonly PropPack propPack;
    private readonly Props props;
    private readonly PropHands propHands;
    private readonly HeldThings heldThings;
    private readonly PlacedProps placedProps;
    private readonly PlaceByGrab placeByGrab;
    private readonly PhoneInHand phoneInHand;
    private readonly PropGhost propGhost;
    private readonly Wrecks wrecks;
    private readonly Staggers staggers;
    private readonly Tumbling tumbling;
    private readonly BallGame ballGame;
    private readonly Throwing throwing;
    private readonly PropHandles propHandles;
    private readonly PropsWindow rpWindow;
    private readonly PropBubbles propBubbles;
    private readonly GameHub games;
    private readonly PropWaits propWaits = new();
    private readonly PropDoings propDoings;
    private readonly PropOwners propOwners;
    private readonly PropSharing propSharing;
    private readonly FlameDrag flameDrag = new();
    private readonly PropOffers propOffers;
    private readonly PropMessages propMessages = new();
    private readonly PropWords propWords;
    private readonly PlainModels plainModels;
    private readonly PropsFrame propsFrame;
    private readonly PropEffects propEffects;
    private readonly DrinkColour drinkColour;
    private readonly StandInLooks standInLooks;
    private readonly StandIns standIns;
    private readonly StandInsFrame standInsFrame;
    private readonly LooseModels looseModels;
    private readonly PropModels propModels;
    private readonly LedAnimation ledAnimation;
    private readonly Leading leading;
    private readonly Walker walker;
    private readonly Following following;
    private readonly HeldHands heldHands;
    private readonly CarryPoser carryPoser;
    private readonly Carrying carrying;
    private readonly CarryWindow carryWindow;
    private readonly Minions minions;
    private readonly WeaponFollow weaponFollow;
    private readonly PropFaces propFaces;
    private readonly HeldFaces heldFaces;
    private readonly GposeSession gposeSession;
    private readonly FacePoseExport facePose;
    internal readonly Faces faces;
    private readonly ToyPosing toyPosing;
    private readonly Toybox toybox;
    private readonly MainTiles quickTiles;
    private readonly QuickBar quickBar;
    private readonly QuickBarWindow quickBarWindow;
    private readonly QuickBarView quickBarView;
    private readonly FilesAhead filesAhead = new();
    private readonly Grips grips = new();
    private readonly Crouching crouching;
    private readonly CrouchFrame crouchFrame;
    private readonly Stances stances;
    private readonly CameraZoom cameraZoom;
    private readonly PovHead povHead;
    private readonly Phone phone;
    private readonly PhoneBodies phoneBodies;
    private readonly PhonePoser phonePoser;
    private readonly PhoneToolbar phoneToolbar;
    private readonly PhoneMouse phoneMouse = new();
    private readonly PhoneCollision phoneCollision = new();
    private readonly PhoneCamera phoneCamera;
    private readonly PhoneFlipCamera phoneFlipCamera;
    private readonly PhoneShape phoneShape;
    private readonly PhoneCaption phoneCaption;
    private readonly PhoneLight phoneLight;
    private readonly PhoneSnap phoneSnap;
    private readonly PhotoKey photoKey;
    private readonly PhoneCrowd phoneCrowd;
    private readonly CrowdLooks crowdLooks;
    private readonly CrowdList crowdList;
    private readonly WornFace wornFace;
    private readonly PhoneFaces phoneFaces;
    private readonly PhonePoseBar phonePoses;
    private readonly Leaning leaning;
    private readonly Tipsiness tipsiness;
    private readonly TipsyScreen tipsyScreen;
    private readonly Leans leans;
    private readonly LeanAgain leanAgain;
    private readonly LeanPoses leanPoses;
    private readonly LeanPlans leanPlans;
    private readonly LeanView leanView;
    private readonly LeanPicker leanPicker;
    private readonly LeanPreview leanPreview;
    private readonly LeanHandles leanHandles;
    private readonly LeanFrame leanFrame;
    private readonly LegHandles legHandles;
    private readonly StandingBody standing;
    private readonly PassedOut passedOut;
    private readonly StatCounts statCounts;
    private readonly SurfaceLook surfaceLook;
    private readonly HandleScreen handleScreen;
    private readonly HandleGhost handleGhost;
    private readonly Grabbing grabbing;
    private readonly Interaction interaction;
    private readonly NamedCommands namedCommands;
    private readonly SwitchCommands switchCommands;
    private readonly SlashCommands slashCommands;
    private readonly PerfScene perfScene;
    private readonly SkinPicker skinPicker;
    private readonly SkinDots skinDots;
    private readonly GrabMesh grabMesh;
    private readonly MouseOwner mouseOwner = new();
    private readonly LegMeasures legMeasures;
    private readonly ArmsHeldBack armsHeldBack;
    internal readonly IdleFaceWindow faceWindow;
    private readonly IdleWearers idleWearers;
    private readonly FaceReasons faceReasons;
    private readonly LooseChains looseChains;
    private readonly HairFalls hairFalls;
    private readonly Dangles dangles;

    internal void OpenMain() => settingsWindow.Open();

    internal Plugin() {
        // ---- the services, the settings, who's a pair
        Skeletons.UseActing(static () => (Acting.Current?.Actor, GposeSession.Puppet));
        UseBodyGuards(static () => Acting.Current?.Actor != null || GposeSession.GposePuppetOn ? SelfActor() : null,
            static who => PassedOut.Is(who) || PassedOut.Me);
        Background.Failed = (name, ex) => Log.Error(ex, $"[background] '{new OurText(name)}' failed");
        store = new SettingsStore(Interface.ConfigFile.FullName, () => actorSettings!.ToSave(), () => pairList!.SyncFileNow(), line => Log.Error($"{new Instead(line, "[settings] couldn't be saved")}"));
        devKey = new DevKey(mainConfig);
        var graphics = new PerfGraphics();
        perf = new Perf(mainConfig, graphics, () => perfScene!.Doing(), part => perfScene!.Count(part), frames => skinPicker!.SayPicks(frames), () => (viewSize, warmUp!.Note));
        autoPairs = new AutoPairs(mainConfig);
        pairs = new Pairs(who => companions!.PairOfCopy(who));
        pairRoster = new PairRoster(mainConfig, autoPairs, pairs);
        pairList = new PairList(store, pairRoster, Save, () => soundPlayer!.Clear());
        knownCodes = new KnownCodes(mainConfig, filesAhead, pairs, Save);

        // ---- the keys, the scene, who holds, carries or leans on whom
        keys = new Keys(config);
        keyConditions = new KeyConditions(config);
        letGo = new LetGoOfAll(keys);
        var kissStances = new Dictionary<nint, KissStance>();
        var handsPosedNow = new Dictionary<nint, BoneSet>();
        scene = new Scene(kissStances, handsPosedNow);
        handFrame = new HandFrame(scene, handsPosedNow, StartLowered, RememberLowered);
        ledAnimation = new LedAnimation(note => companions!.CloneSay(note));
        holds = new Holds(pairs, static _ => { }, static _ => { },
            static _ => { });
        leans = new Leans(mouseOwner, SelfActor);
        handModes = new HandModes(config, keys, holds, leans, () => touches!, static () => { });
        Func<nint, bool> localOne = who => ownActors!.IsLocal(who);
        actorSettings = new ActorSettings(mainConfig, scene, pairs, static (_, _) => false,
            static _ => { });
        names = new Names(pairs, actorSettings, static _ => false, () => ownActors!.Shown);
        var participants = new Consents.Participants(pairs, pairRoster, devKey, names, localOne, Save);
        consents = new Consents(mainConfig, pairs, pairRoster, pairList, participants);
        refusals = new Refusals(pairs, pairRoster);
        consents.Touch.Overstepped = refusals.Overstepped;
        weaponFollow = new WeaponFollow(perf.Time, ex => frames!.Lists?.Bones.Say("weapons couldn't be noted", "weapons", ex));

        // ---- faces, crouching, kisses, what's counted and recorded
        heldFaces = new HeldFaces(scene, pairs.ByCode);
        facePose = new FacePoseExport(mainConfig, Save);
        faces = new Faces(facePose, static (_, _, _) => { });
        crouching = new Crouching(new(() => SelfActor()?.Address ?? 0, () => ownActors!.Shown, who => pairs.For(who)?.Crouching.Crouch ?? 0f),
            (who, level, first) => stances!.LegsByHand(who, level, first), () => clock.Elapsed.TotalSeconds);
        phoneBodies = new PhoneBodies(scene, crouching, who => kissing!.InPose(who));
        unsafe {
            var moves = new SkinMoves { Crouched = crouching.Shifts, CrouchedHung = crouching.Hung, PhoneDrawn = phoneBodies.PhoneDrawn, PhoneHung = phoneBodies.PhoneHungShift };
            skinNow = new SkinNow(moves);
            looseChains = new LooseChains();
            hairFalls = new HairFalls(looseChains);
            kissBones = new KissBones(mainConfig, actorSettings, NoteLowered);
            stances = new Stances(kissStances, scene, crouching, holds, skinNow,
                new(mainConfig, pairs, actorSettings.Of, () => ledAnimation.SelfSwim() != 0),
                new(who => kissing!.Weight(who), static (_, _) => 0f, () => kissing!.GposeNoCrouch), kissBones.KissDone, perf.Time);
            leaning = new Leaning(crouching, scene, new(kissBones.LipsClicked, scene.InCarryPose),
                new(stances.LeanLegs, (who, body, pose, headWas, touched) => { stances.BowUnderLips(who, body, pose, null, headWas, touched); return false; },
                    static (_, _, _, _, _) => false, kissBones.KissDone, Stances.EaseLick), perf.Time);
        }
        statCounts = new StatCounts(mainConfig);
        kissing = new Kissing();
        arms = new Arms();
        renderOrder = new RenderOrder((hook, a1, a2, a3, a4) => frames!.OnRender(hook, a1, a2, a3, a4));
        cameraZoom = new CameraZoom();
        povHead = new PovHead(mainConfig, () => SelfActor()?.Address ?? 0);

        // ---- sounds, liquids, the models we bring, the picture
        sounds = new SoundEngine(() => clock.Elapsed.TotalSeconds, new SoundClips(() => clock.Elapsed.TotalSeconds, SoundClips.ReadClip, Sounds.ClipBad), AudioSessions.WhereTo,
            (what, ex) => Log.Warning($"[sound] {new OurText(what)}: {ex}"), SoundOutput.LowDelay, SoundOutput.Plain) { Last = ears.Behind };
        pairSounds = new PairSounds(mainConfig, pairRoster.SenderOf, pairList.AutoConfigured);
        soundPlayer = new Sounds(mainConfig, sounds, pairSounds, () => propEffects!.Loops());
        var whose = actorSettings;
        ownObjects = new OwnObjects(() => renderOrder.Hooked, () => clock.Elapsed.TotalSeconds);
        companions = new Companions();
        // (their models come by themselves: PropFetch.cs)
        var propShelf = new PropShelf(System.IO.Path.Combine(Interface.GetPluginConfigDirectory(), "rpprops"), PropPack.Beside, PropPack.ListBeside());
        var propFetch = new PropFetch(propShelf, PropPack.Downloads(), PropPack.From(propShelf.List), () => mainConfig.FetchPropsAhead, static (said, ex) => Log.Warning(ex, $"[props] {said}"));
        propPack = new PropPack(propShelf, propFetch, look => plainModels!.RpBakePaths(look), () => standInLooks!.BasePaths, name => standInLooks!.Resource(name));
        standInLooks = new StandInLooks(whose, filesAhead, propPack, () => clock.Elapsed.TotalSeconds);
        standIns = new StandIns(standInLooks, ownObjects, who => propsFrame!.Room.None(who), companions.Unparent, names.Who);
        var looks = new LooseLooks(mainConfig, filesAhead, propPack, standInLooks);
        looseModels = new LooseModels(ownObjects, () => clock.Elapsed.TotalSeconds, () => renderFrame,
            new(looks.LooseZone, looks.LooseMay, looks.LooseReady, looks.LooseDoubt, looks.LooseFilesGone, looks.LooseGiven, propPack.Has, (owner, slot) => standIns.Of(owner, slot) != 0, (owner, slot) => drinkColour!.Arrived(owner, slot), looks.LooseBack, () => props!.Tests() > 0, LooseLooks.LooseWrong,
                model => plainModels!.RpBakeLoaded(model), model => plainModels!.Released(model), (look, why) => plainModels!.RpBakeFails(look, why)));
        propModels = new PropModels(mainConfig, ownObjects, looseModels, looks, standIns);
        overlay = new Overlay(picture, () => GhostPicture.Drawing(mainConfig, picture), () => GhostPicture.Previews(mainConfig), () => perf.Measuring, graphics);
        Ghosts = new GhostPicture(mainConfig, picture, overlay, () => frames!.Lists != null);
        warmUp = new WarmUp(store, sounds, ledAnimation, heldFaces, keyConditions, phoneCollision, faces.Lids);
        frameWatch = new FrameWatch(perf, warmUp);
        frames = new Frames(mainConfig, warmUp, frameWatch, perf, overlay, renderOrder, stances, () => pairEmotes!.Stop());

        // ---- what's under the mouse, kisses, hugs, undressing
        skinPicker = new SkinPicker();

        // ---- the phone, and what's done for its picture
        phoneCamera = new PhoneCamera(mainConfig, way => phone!.SelfieAimedWay(way), cameraZoom.LetGo);
        phoneFlipCamera = new PhoneFlipCamera(mainConfig, () => phone!.FlipSelfie());
        phoneShape = new PhoneShape(mainConfig);
        phoneCaption = new PhoneCaption(mainConfig, Save);
        phoneLight = new PhoneLight(mainConfig, ownObjects);
        phoneSnap = new PhoneSnap(() => phone!.IsOut, () => phone!.ShotOnScreen(), phoneCaption, soundPlayer);
        photoKey = new PhotoKey(() => phone!.PhotoKeyOurs(), () => phone!.PhotoKeyMayKeep(), phoneSnap.Ask);
                phoneCrowd = new PhoneCrowd(mainConfig, standIns.IsOne);
        unsafe {
            crowdLooks = new CrowdLooks(phoneCrowd, scene, new() {
                Busy = who => phoneBodies.CrowdBusy(who), HipsFree = phoneBodies.PhoneHipsFree,
                TurnHips = (body, pose, hips, turn, touched) => phonePoser!.TurnHips(body, pose, hips, turn, touched),
                TurnFace = (actor, body, pose, neck, head, lens, chest, touched, share) => phonePoser!.FaceLens(actor, body, pose, neck, head, lens, chest, touched, share),
                TurnEyes = (actor, at, weight, held, skull, restHead) => phonePoser!.LookEyesAt(actor, at, weight, held, skull, restHead),
                Turned = phoneBodies.NotePhoneTurn,   // (a hand on them: put on them as they're turned - PhoneHands.cs)
                Forget = phoneBodies.ForgetCrowdFace,
            });
        }
        var lists = new PickList();
        wornFace = new WornFace(mainConfig, Save);
        signSelection = new SignSelection(devKey);
        signEdits = new SignEdits(mainConfig, holds, phoneCrowd, mouseOwner, pairs, Save);
        phoneFaces = new PhoneFaces(mainConfig, wornFace, heldFaces, signSelection, signEdits, Save);
        crowdList = new CrowdList(mainConfig, phoneCrowd, wornFace, lists, signSelection, signEdits, Save);
        walker = new Walker(mainConfig, Save, new(() => config, static () => false, () => leading!.ClaimLead()));
        var propKeys = new PropKeys();
        props = new Props(propPack, mainConfig, new(() => SelfActor()?.Address ?? 0, () => propHands!, RpSceneMade, propKeys.Host, said => propDoings!.Say(said)));
        PropThroats.Others throats;   // (what a swallow asks, and how the neck is written: as the mouth is)
        unsafe { throats = new(static _ => false, FarFromCamera, PosedBones.PutBack, PosedBones.Write); }
        propFaces = new PropFaces(() => props.Scene, () => props.Count > 0, who => idleWearers!.FaceElsewhere(who),
            new((body, who, index, current) => phonePoser!.StartAfterPhone(body, who, index, current),
                (body, who, index, start, result, touched) => phonePoser!.RememberAfterPhone(body, who, index, start, result, touched),
                (who, index) => phonePoser!.PosedByOthers(who, index),
                (who, at, weight, furthest, skull, restHead) => phonePoser!.TurnEyesTo(who, at, weight, furthest, skull, restHead),
                (who, skull, restHead) => phonePoser!.EyesOnLensAgain(who, skull, restHead)), throats);
        placedHands = new PlacedHands(handFrame, NoteLowered);
        grabMesh = new GrabMesh();
        skinDots = new SkinDots(holds, grabMesh, skinNow);
        var slapsFelt = new System.Collections.Concurrent.ConcurrentQueue<Action>();   // (felt in the bone update, with the rest that jiggles)
        // (what's told of the props to what they do beside being there)
        var propsSeen = new PropsSeen(props, () => propFaces.Mouths.Known, propFaces.Mouths.LipsOf, who => propsFrame!.Sight.Unseen(who), props.Holder,
            (who, side) => propHands!.RpArmOf(who, side) is { } arm && arm.Weight > .3f ? (arm.WristWorld, arm.FingersWorld) : null, RagAround.RpHits);
        var shown = new PropPicture(overlay, Ghosts.GhostHostReady, () => Ghosts.PictureOn, () => picture.Smoke.On(Environment.TickCount64), () => picture.Screen.On(Environment.TickCount64), () => viewSize);
        var air = new SmokeAir(new Random());
        var flash = new PropFlash(props, () => propPack.Rigs, new(who => propModels.By(who, RpFlashSlot), PropBones.Put, ObjectAlive));
        var heard = new PropSounds(propsSeen, sounds, new((name, at, volume, far, source) => soundPlayer.Play(name, at, volume, far: far, source: source), pairSounds.Allow, () => config.SoundVolume * soundPlayer.GameVolume(), soundPlayer.From, soundPlayer.Clip),
            () => config.RpSounds, air.Chance);
        propEffects = new PropEffects(propsSeen, shown, air, flash, heard, () => config.RpSmoke);

        // ---- the hands
        freeArms = new FreeArms(crouching.PosedNow);
        armsHeldBack = new ArmsHeldBack(scene, freeArms);
        handOverlay = new HandOverlay();
        var phoneControls = new PhoneControls(mainConfig, Save);
        phone = new Phone(mainConfig, keys, holds, ledAnimation, () => fight!.Active,
            phoneFaces, signSelection, wornFace, heldFaces, phoneMouse, phoneCollision, phoneCamera, phoneShape, phoneLight, phoneCaption, phoneControls,
            pairs, Save, () => propDoings!.PhoneMakeRoom(), () => propDoings!.SwapPhoneHand(),
            signEdits, mouseOwner, () => settingsWindow!.IsOpen);
        handPoser = new HandPoser(mainConfig, perf, pairs, () => fight!.Active, scene,             handDemo, handFrame, phone, phoneBodies);
        ownActors = new Actors();
        fight = new Fight(mainConfig, companions, handPoser, soundPlayer, pairs,
            pairRoster, keys, statCounts,
            new(() => grabbing!.EndGrab(), consents.FightToldNo, consents.AskFight));
        fightWindow = new FightWindow(fight, consents, mainConfig, Save, pairs);
        dangles = new Dangles(pairs.ByCode, actorSettings, new(actorSettings.Mine, ownActors.Is,
            scene.InCarryPose, (who, zone) => holds.AnyHandOn(who, zone)?.Stroking,
            who => signs!.HandsBusy(who), CarryLooseWithin, () => ownActors.InScene, () => InPvPMatch, () => InCutscene));

        // ---- handles, DPS actors, ropes and drips
        surfaceLook = new SurfaceLook(overlay, picture, Ghosts.GhostHostReady, PropGhost.RpSpotUnder, standIns);
        handleScreen = new HandleScreen(phone.LensNow);
        handleGhost = new HandleGhost(config, mouseOwner, handleScreen, Ghosts, overlay, picture);
        drinkColour = new DrinkColour(props, () => clock.Elapsed.TotalSeconds, propModels.ModelOf, propPack.FolderOf);
        phonePoser = new PhonePoser(mainConfig, phone, phoneCamera, phoneShape, phoneBodies,
            scene, holds, handPoser, placedHands, skinNow, propModels, crouching, stances, faces,
            pairs, handFrame);
        legMeasures = new LegMeasures(new(
            all => { stances.AddLegMeasures(all); games!.Around.Rides.Bodies.Measured(all); games.Around.Cuffs.Measured(all); },
            who => stances.MeasureLegs(who) || games!.Around.Rides.Bodies.Measures(who) || games.Around.Cuffs.Has(who)));

        // ---- toys, climaxes
        toyPosing = new ToyPosing();
        toybox = new Toybox();
        tipsiness = new Tipsiness(mainConfig, pairs.ByCode, new(() => SelfActor()?.Address ?? 0, Tipsiness.Place.Here), new(who => standing!.SwayOf(who), who => passedOut!.Lids(who), who => passedOut!.ShortOfBreath(who)), () => RpClock);
        var breath = new Breath();

        // ---- leaning, props
        leanView = new LeanView(overlay, standIns);
        propGhost = new PropGhost(config, propPack, Ghosts, overlay, surfaceLook, leanView);
        leanPoses = new LeanPoses(config, grips, mouseOwner, propFaces, leans);
        propHands = new PropHands(props, propFaces, propEffects, faces, leaning, tipsiness, grips, handPoser, placedHands, toyPosing, () => standing!, () => config,
            new(leans, leanPoses, leanView, () => touches!),
            (who, side) => throwing!.RpFollows(who, side),
            new(holds.Stowed, flameDrag.RpDraggedBy, (who, side) => phoneInHand!.In(who, side), (who, side) => phoneInHand!.Carry(who, side), phonePoser.StartAfterPhone, phonePoser.RememberAfterPhone, scene.Posed.Has, handPoser.PoseSignFingers, CurrentTransform,
                (who, cloud, points, keep, which) => SkinPointsNow(who, cloud, points, which: which, keep: keep)));
        heldThings = new HeldThings(props, propHands);
        placedProps = new PlacedProps(props, () => tumbling!.Lifted, id => tumbling!.RpMoving(id));
        propDoings = new PropDoings(props, toybox, propWaits, propModels, propHands, drinkColour, grips, () => config, Save,
            new(item => propOwners!.RpAdopt(item), placedProps),
            new(() => standing!, leans, leanView, (me, side) => leanAgain!.Remember(me, side), (me, side) => leanAgain!.Can(me, side),
                (me, side, arm, lean, spot) => leanPlans!.LeanPut(me, side, arm, lean, spot)),
            new(phone, holds, () => propsFrame!.KeepNone(), type => throwing!.RpSmokeOf(type), item => throwing!.RpTossIt(item),
                item => throwing!.RpAimThrow(item), scene => throwing!.RpTossStep(scene), id => throwing!.FromSix(id),
                (item, use, target, does) => propSharing!.RpUpToThem(item, use, target, does), dt => propSharing!.RpSharingStep(dt)));
        propDoings.Dines(new Dining(propDoings, props, propWaits));
        propOwners = new PropOwners(consents, propKeys, props, propHands, propDoings, looseModels, pairs.ByCode, placedProps, pairs.NameOf);
        propSharing = new PropSharing(mainConfig, consents, props, propHands, propDoings, propWaits, propOwners, scene, faces, companions, pairs, leans, type => throwing!.RpSmokeOf(type));
        var map = new TumbleMap(RagAround.Look, RagAround.RpHits);
        wrecks = new Wrecks(looseModels, propModels, soundPlayer, propEffects, map.Hits.Invoke);
        staggers = new Staggers(scene, handFrame, ledAnimation);
        tumbling = new Tumbling(mainConfig, props, propOwners, propMessages, placedProps, propGhost, propFaces, mouseOwner, soundPlayer, wrecks, staggers,
            pairs, consents, map);
        ballGame = new BallGame(mainConfig, props, propPack, propDoings, propOwners, propMessages, tipsiness, soundPlayer, tumbling, Save, map);
        throwing = new Throwing(mainConfig, props, propHands, propDoings, propWaits, propSharing, propMessages, propFaces, placedProps, propGhost,
            mouseOwner, soundPlayer, tumbling, ballGame, new BallKeys(mainConfig, Save), wrecks, propPack, propEffects, companions, consents, map);
        var propMakers = new PropMakers(props, pairs);
        propWords = new PropWords(mainConfig, props, propPack, propHands, drinkColour, propOwners, propSharing, propMessages, pairs, pairRoster,
            placedProps, tumbling, throwing, propMakers);
        plainModels = new PlainModels(mainConfig, props, propPack, propModels, looseModels, ownObjects, standInLooks, propMessages, placedProps);
        // (a kiss, a mouth that's busy, someone being carried: the head's theirs. And whom a phone has turned to its lens)
        propsFrame = new PropsFrame(props, mainConfig, propModels, looseModels, propFaces, propEffects, drinkColour,
            propHands, propDoings, holds.Stowed, placedProps, plainModels, wrecks, new(who => faces.Busy(who) || scene.CarryMoved(who), who => phoneBodies.PhoneTurned(who, thisFrame: true)),
            new(heldThings, ballGame), new(props, propPack, drinkColour, who => propHands.RpTrack(who), side => toybox.HeldIn(side) >= 0, propDoings));
        HearProps(propMakers);
        unsafe {
            passedOut = new PassedOut(mainConfig, tipsiness, breath, pairs.ByCode, new(() => SelfActor()?.Address ?? 0, pairs, () => tipsiness.Off || InDuty || Moment.GPosing || fight.Down),
                new(who => games!.Around.Seats.Asleep(who) is var stays ? (Seated(who) || stays != OutSeat.None, standing!.Leant(who), stays) : default, fight.FightSkeletonOf, kissBones.KissDone), [
                    // (pairs are told so. No hand's left on anything, locked or not: it stayed up there, the arm drawn out to it. Not what everything
                    // let go of does besides: a leash stays where it is, pairs' hands stay on you)
                    new("the phone", _ => phone.PutAway()),
                    new("a sign", _ => signSelection.LowerPhoneSign()),
                    new("props", props.EmptyHands),   // (what's in the hands: gone. With loose props it would fall)
                ], () => RpClock);
        }
        unsafe {
            standing = new StandingBody(pairs.ByCode, leans, tipsiness, crouching, passedOut, scene, overlay, new() {
                Me = () => SelfActor()?.Address ?? 0, Pairs = pairs, Leashed = static _ => false, Busy = phoneBodies.CrowdBusy, Kissed = kissing.InPose, Carried = scene.InCarryPose, Rests = who => games!.Around.Rests(who),
                Phones = phoneBodies.InPhonePose, LinedUp = static _ => false, AtLips = propHands.RpAtLips, Holds = () => holds.HandBusy(0) || holds.HandBusy(1), Looks = () => Environment.TickCount64 - leanView.LastLook < 500, Slides = () => leans.Slid == (SelfActor()?.Address ?? 0) ? leans.LeanSide() : -1,
                Lies = (who, side) => propHands.RpArmOf(who, side) is { } arm && arm.Weight > .45f && arm.Type.StartsWith("lean", StringComparison.Ordinal),
                Leg = (who, side) => legHandles!.LegWanted(who, side), LegsBack = () => legHandles!.ResetPoses(), LegDragged = () => legHandles!.FootDragged(), TakeStance = stances.Take,
                HeelsLift = stances.HeelsLiftModel, Skin = leanView.LeanSkinOf, Posed = kissBones.KissDone,
            }, () => RpClock);
        }
        leanPlans = new LeanPlans(leans, leanPoses, standing, propHands, grips);
        // (hands on people: from where you stand, the props' arms)
        var tugs = new TailTugs(handFrame);
        touches = new PeopleHands(mainConfig, pairs, consents, props, propPack, propHands, leanPoses, new LeanPlans(leans, leanPoses, null, propHands, grips), skinNow, leans, tugs, staggers, soundPlayer);
        holds.OnSomebody = touches.Holds;
        touches.Cleared = () => { touchPicker!.Drop(); handModes.Forget(); };
        // (a pair carried, hand in hand with one, and walking together either way)
        carryPoser = new CarryPoser(scene, new(phonePoser.CarryPhoneSide, phonePoser.Placed, phonePoser.PlacePhone), () => handPoser, Fight.FightRestBones);
        carrying = new Carrying(mainConfig, scene, pairs, pairRoster, carryPoser, consents);
        windows.AddWindow(carrying.Shows(carryWindow = new CarryWindow(carrying)));
        heldHands = new HeldHands(mainConfig, pairs, consents, touches, leans, propDoings.FreeHand, who => scene.CarryMoved(who));
        (touches.Joins, touches.JoinsSaid) = (heldHands.Place, heldHands.Said);
        touches.Taken = (who, side) => scene.Carries.Takes(who, side);
        consents.HandsNotNow = () => scene.Carries.Count > 0 && SelfActor() is { } me && scene.CarryMoved(me.Address);
        minions = new Minions(mainConfig, pairs, touches, props, propDoings.FreeHand, side => phone.IsOut && phone.HandSide == side, map, Save, throwing, tumbling, consents,
            me => leans.ArmsOf(me) != 0, me => standing!.Stays(me));
        windows.AddWindow(minions.Shows(new MinionWindow(mainConfig, minions, Save)));
        leading = new Leading(mainConfig, pairs, heldHands, carrying);
        touchPicker = new TouchPicker(mainConfig, touches, propDoings, handModes, skinNow, who => pairRoster.IsPair(who) || devKey.StrangersTest || localOne(who), () => UiScale);
        leanAgain = new LeanAgain(leans, props, holds, propHands, propDoings, standing, phone);
        tipsyScreen = new TipsyScreen(mainConfig, tipsiness, passedOut, soundPlayer, overlay, picture, new(() => SelfActor()?.Address ?? 0, () => phone.IsOut && phone.Mode != 2, () => GameGui.GameUiHidden && InCutscene), Ghosts.GhostHostReady, () => RpClock);

        // ---- grabbing, following, and what of it pairs hear
        grabbing = new Grabbing(config, holds, mouseOwner, handleScreen, handleGhost, freeArms, actorSettings, pairs.All,
            () => UiScale, ComboLabel, PluginTip.Show, perf, tipsyScreen, propDoings, phone,
            (mouse, grabOn) => { if(!placeByGrab!.Place(mouse) && grabOn) leanPicker!.LeanHover(mouse); }, touchPicker);   // (the group key alone can still put a prop down)
        interaction = new Interaction(config, keys, grabbing, phone, () => frames.HandsRunning);
        legHandles = new LegHandles(mouseOwner, handleScreen, handleGhost, grabbing, pairs, () => UiScale, PluginTip.Show);
        leanPicker = new LeanPicker(config, leans, leanAgain, leanPlans, leanView, standing, props, propPack, propHands, surfaceLook, overlay, Ghosts,
            mouseOwner, phoneMouse, grabbing, holds.HandBusy);
        leanPreview = new LeanPreview(config, leans, leanPicker, grips, propHands, handPoser, overlay, Ghosts);
        leanHandles = new LeanHandles(config, leans, leanPicker, standing, propHands, mouseOwner, grabbing, handleGhost, legHandles, keys, () => UiScale, PluginTip.Show);
        leanFrame = new LeanFrame(config, leans, leanAgain, leanPicker, leanPoses, standing, propPack, props, propHands, mouseOwner, pairs.All);
        propOffers = new PropOffers(mainConfig, props, propDoings, propSharing, propHands, standing, tipsyScreen, flameDrag, mouseOwner.BlockGrab, Image);
        var propMenus = new PropMenus(props, propDoings, propOwners, propMakers);
        var limbHandle = new LimbHandle(mouseOwner, handleScreen, handleGhost, () => UiScale, PluginTip.Show);
        propHandles = new PropHandles(config, keys, props, placedProps, propGhost, propModels, propDoings, propOwners, propFaces, mouseOwner, surfaceLook, tipsyScreen,
            propHands, limbHandle, grabbing, propOffers, overlay, Save, leanView,
            propMenus, ballGame, tumbling, throwing);

        // ---- what was kept from last time
        SupportSessions.Start(Interface.GetPluginConfigDirectory(), SupportSessions.Versions(), Log);
        knownCodes.LoadKnownCodes();
        var endpoint = SyncEndpoint.Parse(config.SyncServer);
        LoggingOn = config.DebugLog;
        ChatQuiet = config.ChatMuted;
        Log.Event("NPC copy", $"{PluginInfo.PluginName} {typeof(Plugin).Assembly.GetName().Version} loaded (keep NPCs in view: {config.KeepNpcsInView})");
        if(!ArmFewCores()) Log.Warning("[arm] APE's own number of cores kept");
        pairList.GiveAutoPrefsCodes();
        consents.AutoPrefsFollow();
        // (the original's "just let them" may have come along with its settings: here you're asked till you say otherwise)
        if(!config.RpFedAsks) { config.RpFedAsks = true; if(config.RpFed == 1) config.RpFed = 0; Save(); }

        // ---- the windows, and the commands behind them
        var bindings = new KeyBindings(mainConfig, keys, Save);
        // (each window samples the same buttons at its own pace)
        MainTiles MakeTiles() => new(mainConfig, fight, phone, phoneSnap, dangleWindow!, faceWindow!, signSelection, signsWindow!, props, rpWindow, characterStatus!, games!, carrying, heldHands, minions);
        // (registered first, before the windows its buttons open)
        var mainPanel = new Lazy<MainPanel>(() => new(mainConfig, bindings, MakeTiles(), new RightNow(mainConfig, handModes, fight, propDoings, phone, carrying, heldHands, minions), interactionStop!, Ghosts, introWindow!, optionsWindow!,
            quickBarWindow!, quickBar!, pairListView!, syncToolbar!, pairs.All, onlineCount!, serverLink!, Save));
        windows.AddWindow(settingsWindow = new SettingsWindow(mainPanel, () => frames.Lists?.Resting, () => renderOrder.Problem));
        var pairMenu = new PairSettingsMenu(mainConfig, pairList, pairSounds, consents, (ref Settings.EmotePolicy policy, float width) => optionsWindow!.EmoteSwitch(ref policy, width, true));
        windows.AddWindow(pairPermissions = new PairPermissionsWindow(mainConfig, pairRoster, pairList, pairSounds, consents, pairMenu, () => serverLink!, Save));
        // (what it says of the connection is made further down)
        var connection = new Lazy<SettingsConnection>(() => new(pairRoster, autoPairs, pairs, serverLink!, onlineCount!, mainConfig, pluginLinks));
        var takeOver = new TakeOver(mainConfig, Interface.ConfigFile.FullName, System.IO.Path.Combine(Interface.ConfigFile.DirectoryName!, Entry.OriginalInternalName), static () => !Client.IsGPosing,
            uids => serverLink!.PairsCame(uids), () => { (LoggingOn, ChatQuiet) = (mainConfig.DebugLog, mainConfig.ChatMuted); pairList.GiveAutoPrefsCodes(); Save(); });
        optionsWindow = new OptionsWindow(mainConfig, keys, keyConditions, Ghosts, pluginLinks, connection, takeOver, Save, c => { if(keys.UpdateKeyCapture(c)) Save(); }, bindings.BindingButton);
        windows.AddWindow(optionsWindow);
        // (who lets go when everything's let go of, in this order: tests/StopAll/order.txt)
        letGo.Add("hands leaning on something", leans.LetGo);
        letGo.Add("hands on people", touches.LetGo);
        letGo.Add("holding hands", heldHands.LetGo);
        letGo.Add("carrying", carrying.LetGo);
        letGo.Add("your minion", minions.PutDown);
        letGo.Add("a grab", grabbing.EndGrab);
        letGo.Add("elbows swung by hand", grabbing.FreeElbowsLetGo);   // (back to the animation's)

        // ---- the heart, GPose, IPC and the smaller windows
        gposeSession = new GposeSession(store, actorSettings, ownObjects, standIns, companions, pairs, holds, stances, standing, grabbing, Save);
        dangleWindow = new DangleWindow(mainConfig, Save);
        windows.AddWindow(dangleWindow);
        pairEmotes = new PairEmotes(mainConfig, leaning, pairRoster, pairs, signSelection, holds, fight, ownActors, phone,
            new() { AutoPref = pairList.AutoPrefForUid, MakeAutoPref = pairList.AutoPrefMakeForUid, Ask = consents.ConsentPrompt, Save = Save });
        faceWindow = new IdleFaceWindow(mainConfig, wornFace, phoneFaces, heldFaces, facePose, signSelection, pairEmotes, phone, Save);
        windows.AddWindow(faceWindow);
        phonePoses = new PhonePoseBar(phoneFaces, wornFace, lists, faceWindow, signEdits, Save);
        phoneToolbar = new PhoneToolbar(mainConfig, phone, phoneControls, keys, phoneCamera, phoneShape, phoneCaption, phoneLight, phoneSnap, photoKey,
            phoneCrowd, phonePoses, crowdList, Save);
        characterStatus = new CharacterStatus(mainConfig, pairs, companions.HiddenForClone);
        hiddenNamePlates = new HiddenNamePlates(() => companions.AnyCopies, address => companions.PairHidden(address, false));
        targetCircle = new TargetCircle(address => companions.PairHidden(address, true));
        signs = new Signs(mainConfig, signSelection, pairEmotes, fight, holds, scene, handPoser, placedHands, leaning, faces,
            phoneFaces, phoneCrowd, pairs,
            phone, phoneBodies,
            new(handFrame.StartAfterHands, handFrame.RememberAfterHands, Lowered), signEdits,
            static (_, _) => false, static _ => false, LiveHands.HandsOffBeyond, ByAddress.Map<PutArm>());
        idleWearers = new IdleWearers(mainConfig, scene, actorSettings, faces, heldFaces, phoneCrowd, signs, pairEmotes, props, propFaces, tipsiness, ledAnimation,
            pairs, phone);
        faceReasons = new FaceReasons(mainConfig, faces, idleWearers, propFaces, crowdLooks, handFrame, pairs, phone);
        var quickCatalog = new QuickCatalog();
        quickBar = new QuickBar(mainConfig, quickCatalog, Save);
        windows.AddWindow(signsWindow = new SignsWindow(signs, signSelection, pairEmotes, mainConfig, width => optionsWindow.EmoteSwitch(ref mainConfig.PairEmotes, width), devKey, Save,
            quickBar, signEdits));

        // ---- stopping, commands, what pairs are told and tell
        interactionStop = new InteractionStop(mainConfig, propDoings, signs, wornFace, fight, letGo.Now, phone, mouseOwner, signEdits, Save);
        signHandles = new SignHandles(signs, signEdits, signSelection, signsWindow, pairEmotes, phone, phoneFaces, phoneCrowd, holds,
            mouseOwner, grabbing, handleGhost, handleScreen);
        namedCommands = new NamedCommands(wornFace, phoneFaces, signSelection, signs, pairEmotes, phone, Save);
        switchCommands = new SwitchCommands(mainConfig, Save);
        perfScene = new PerfScene(pairs, scene, legMeasures, props);
        stateOut = MakeStateOut();
        stateIn = MakeStateIn();
        remoteStates = new RemoteStates(pairs, stateIn, consents, refusals, props, propWords);
        remoteHands = new RemoteHands(pairs, pairRoster, remoteStates, companions);
        serverLink = new ServerLink(mainConfig, pairRoster, autoPairs, knownCodes, pairList, pairSounds, consents, pairs, remoteStates,
            stateIn, stateOut, endpoint, remoteHands, pairEmotes, holds);
        onlineCount = new OnlineCount(serverLink);

        // ---- what there is to play (GameHub.cs: where it comes in)
        var propWishes = new PropWishes(propPack, propDoings, side => props.Held(props.Me, side)?.P.Id ?? 0);   // (picked before it was here)
        games = new GameHub(new(mainConfig, Save, props, propPack, propWishes, propModels, propDoings, propWaits, propOwners, propKeys, placedProps, propHandles, propSharing, propHands, propFaces, propEffects, looseModels, grips,
            ballGame, pairs, pairRoster, pairSounds, serverLink, soundPlayer, sounds, phone, phoneCamera, phoneFlipCamera, walker, standing, leanView, tipsiness, crouching, kissBones, scene, fight, ledAnimation,
            overlay, Ghosts, quickBar, keys, ownObjects, devKey, new(holds, pairs)));
        games.Join();
        following = new Following(mainConfig, walker, pairs, heldHands, carrying, leading, letGo, games.Walks, games.Faces);
        (leading.Follows, leading.TakeOver) = (() => following.Owner, following.GiveUp);
        povHead.Also(games.InHead);
        idleWearers.AtTables(games.FaceFor);
        passedOut.Stands(stances.HeelsLiftModel, who => standing.SwayOf(who).Much > 0);
        games.AddWindows(windows);
        serverInfoBar = new ServerInfoBar(mainConfig, serverLink, pairRoster, new NearbyPairs(pairs), settingsWindow, optionsWindow);
        pairListView = new PairListView(mainConfig, pairRoster, pairList, autoPairs, pairSounds, serverLink, pairs.ByIdent, pairMenu,
            new PairAudioUi(mainConfig, consents, pairList, pairSounds));
        syncToolbar = new SyncToolbar(mainConfig, serverLink, autoPairs, pairRoster, pairSounds, pairListView, optionsWindow.Consent);
        windows.AddWindow(characterStatus.Window = new StatusWindow(mainConfig, characterStatus));

        // ---- the Quick Bar and the last windows
        windows.AddWindow(rpWindow = new PropsWindow(mainConfig, propWishes, props, propDoings, heldThings, placedProps, propOffers, propMenus, tipsiness,
            devKey, Save, phone, quickBar, ballGame, throwing)); games.PropsWanted += rpWindow.Toggle;
        propBubbles = new PropBubbles(mainConfig, props, propDoings, placedProps, propOffers, propSharing, rpWindow, propMenus, Save, throwing, phone);
        quickTiles = MakeTiles();
        // (what can go on the Quick Bar, in the picker's order)
        quickCatalog.Add(new QuickTiles(mainConfig, quickTiles).Sources);
        quickCatalog.Add(new QuickProps(mainConfig, propPack, propWishes, props, propDoings, propWaits, holds, devKey, ballGame, placedProps).Source);
        quickCatalog.Add(new QuickSigns(mainConfig, phone, phoneFaces, signSelection, pairEmotes, signs).Source);
        quickCatalog.Add(new QuickFaces(mainConfig, phone, phoneFaces, wornFace, heldFaces, Save).Source);
        var quickPickWindow = new QuickPickWindow(quickBar, quickCatalog);
        windows.AddWindow(quickBarWindow = new QuickBarWindow(quickBar, quickCatalog, quickPickWindow));
        windows.AddWindow(quickPickWindow);
        quickBarView = new QuickBarView(quickBar, quickCatalog, quickBarWindow, quickPickWindow);
        introWindow = new IntroWindow(mainConfig, Save);
        windows.AddWindow(introWindow);
        phoneInHand = new PhoneInHand(phoneBodies, phone, phonePoser, propHands);
        placeByGrab = new PlaceByGrab(props, placedProps, propDoings, propGhost, propFaces, grabbing, leanView, leanPicker, surfaceLook, overlay);
        armsAhead = new ArmsAhead(pairs, arms);
        crouchFrame = new CrouchFrame(mainConfig, keys, crouching, stances, standing, actorSettings, ownActors, holds, pairs, phoneMouse, phonePoser, gposeSession);
        drool = new Drool(faces, propEffects);
        kissFrame = new KissFrame(kissBones, stances, crouchFrame, phonePoser, perf);
        standInsFrame = new StandInsFrame(standIns, propModels, companions);
        frameStart = new FrameStart(mainConfig, mouseOwner, perf, keys, phone, settingsWindow, optionsWindow, introWindow, new HiddenLooks(mainConfig, overlay, pairs));

        slashCommands = new SlashCommands(new(settingsWindow, optionsWindow, introWindow, dangleWindow, faceWindow, signsWindow, rpWindow, games.Window, quickBarWindow),
            namedCommands, switchCommands, interactionStop, characterStatus, quickBar, phone, phoneSnap, signs, fight, tumbling, throwing, tipsiness, games, carrying, heldHands, minions);
        endings = new Endings(Stops);

        // ---- told by the game, Dalamud and each other from here on
        // Dalamud hides plugin drawing in GPose by default - and the grab / slap overlay is drawing, so keep it on there
        Interface.UiBuilder.DisableGposeUiHide = true;
        Interface.UiBuilder.DisableCutsceneUiHide = true;   // and in cutscenes
        Interface.UiBuilder.DisableUserUiHide = true;       // and with the game's UI hidden (the grabbing still works then)
        SharpFonts.Start(Interface.UiBuilder, Client.ClientLanguage);
        Interface.UiBuilder.ResizeBuffers += overlay.Resizing;
        Interface.UiBuilder.Draw += overlay.FrameOver;   // (on its own, and first: a frame ends also while we're loading, or if our drawing fails)
        Interface.UiBuilder.Draw += frames.OnDraw;
        Framework.Update += frames.OnFrameworkUpdate;
        warmUp.Start();   // (all our code compiled ahead - Warm.cs)
        PluginStarts.Listen();
        Client.Logout += endings.OnLogout;
        ContextMenu.OnMenuOpened += pairPermissions.OnPairMenuOpened;
        Interface.UiBuilder.OpenMainUi += settingsWindow.Open;
        Interface.UiBuilder.OpenConfigUi += settingsWindow.Open;
        slashCommands.Listen();
        PresenceStart();
        Presence.Gone += actorSettings.StopEditing;
        Presence.Gone += mouseOwner.Gone;
        Presence.Left += ballGame.RpRoundsLeft;
        mouseOwner.HandLetGo += up => leans.LeanReleased(up, handModes.Locked);
        // (a hug asks just once and gives up after 4 s - behind a crowd asked for every frame it might never get its turn)
        UseSkins(() => config.SurfaceSkin, static _ => false, () => SelfActor()?.Address ?? 0);
        SkinDropped += looseChains.ForgetHairSet;
        Presence.Gone += SkinGone;
        Presence.Left += SkinsLeft;
        var measuredTurns = new MeasuredTurns();
        UseMeasured(new() {
            Wanted = () => config.MeasuredSpots, On = () => config.Enabled, Ready = () => warmUp.LibrariesReady, Tied = measuredTurns.Tied,
            MayGrab = who => pairRoster.IsPair(who) || localOne(who) || devKey.StrangersTest, ShotAt = measuredTurns.ShotAt, Who = names.Who,
        });
        SkinPrepared += skinNow.Prepare;
        SkinDropped += skinNow.Drop;
        CrashNote.Start(Interface.GetPluginConfigDirectory(), typeof(Plugin).Assembly.GetName().Version?.ToString() ?? string.Empty, line => Log.Warning($"{new OurText(line)}"), SupportLog.Now?.File ?? string.Empty);   // (before the first hook)
        if(CrashNote.Now?.ClosedDrawing == true) picture.TurnOff(OverlayGate.Crashed);
        renderOrder.HookRender(clock.Elapsed.TotalSeconds);
        walker.StartHook();
        PlatesTold(true);
        // (off: nothing of ours on the plates, and nobody's hidden. Dalamud goes through all of them, every frame, for whoever's told)
        frames.Rests = rests => { if(!GameHooks.Closed) PlatesTold(!rests); };
        frames.Open = () => { if(quickBar.Shown()) return true; foreach(var window in windows.Windows) if(((Window)window).IsOpen) return true; return false; };
        var fetchBubble = new FetchBubble(mainConfig, propWishes, Save, () => phone.IsOut);
        frames.Start(MakeFrameLists(slapsFelt, new DrawnDeltas(), () => { propPack.Keep(); propWishes.Step(); fetchBubble.Draw(); }));   // (last: from here on the frame runs)
    }

    private bool platesTold;
    private void PlatesTold(bool on) {
        if(on == platesTold) return;
        platesTold = on;
        if(!on) {
            NamePlates.OnNamePlateUpdate -= characterStatus.Write;
            hiddenNamePlates.StopWriting();
            hiddenNamePlates.StopHidingNodes();
            targetCircle.StopListening();
            return;
        }
        NamePlates.OnNamePlateUpdate += characterStatus.Write;   // (first: a hidden one shows none)
        hiddenNamePlates.Listen();
        targetCircle.Listen();
    }

    // ---- the props: what the scene asks, and who hears of what becomes of them

    /// <summary>What the scene asks, and who hears of what happens in it.</summary>
    private void RpSceneMade(PropScene scene) {
        PropScene.Throwable = p => tumbling.RpTumbles(p) && !PropScene.BurnsDown(p);
        (scene.HandTaken, scene.Easiest) = ((who, hand) => SelfActor()?.Address == (nint)who ? !propDoings.FreeHand((nint)who, RpSide(hand)) : holds.Stowed((nint)who, RpSide(hand)), propHands.RpEasiest);
        scene.FeedReady = propHands.RpFeedReady;
        scene.Permission = propSharing.RpAllows;
        scene.Caught += propSharing.RpCaught;
        scene.Ended += (r, why) => { if(why == PropScene.OutOfReach && SelfActor()?.Address == (nint)r.Actor) propDoings.Say("Too far away. Step closer."); else if(why == PropScene.NoAnswer && SelfActor()?.Address == (nint)r.Actor) propDoings.Say($"{propSharing.RpFirstName((nint)r.Interviewee)} didn't say yes."); };
        scene.Strain = propHands.RpStrain;
        throwing.RpTossReady(scene);
        scene.Drank += (p, ml) => { if(SelfActor()?.Address == props.Holder(p)) tipsiness.Drank(p, ml); };
        scene.Dragged += p => { if(SelfActor()?.Address == props.Holder(p) && p.Like == "rp_joint") tipsiness.Dragged(p.Took, props.Find(p.Id, out var item) && propDoings.Auto(item)); };
    }

    /// <summary>Who keeps something by the prop, or by who has it.</summary>
    private void HearProps(PropMakers propMakers) {
        propDoings.Begun += propMessages.Began;
        propOwners.Passed += propMessages.Passed;
        propOwners.TakenElsewhere += propSharing.TakenElsewhere;
        props.Taken += item => drinkColour.Look(item);
        props.Taken += propMakers.Made;
        props.Leaves += item => placedProps.StopPlacing(item.P.Id);
        props.Gone += item => {
            looseModels.LooseDrop((nint)item.P.Owner, item.Slot);
            drinkColour.Forget(item.P.Id);
            propMessages.Forget(item.P.Id);
            props.Exchanges.Forget(item.P.Id);
            props.Flights.Forget(item.P.Id);
            tumbling.RpTumbleGone(item.P.Id);
            throwing.RpTossGone(item.P.Id);
            ballGame.Forget(item.P.Id);
            heldThings.Forget(item.P.Id);
            plainModels.Forget(item.P.Id);
            propHands.RpForgetEdit(item.P.Id);
            placedProps.Forget(item.P.Id);
            games.Pool.Place.PoolGone(item.P.Id);
        };
        props.Clearing += () => { throwing.RpTumbleStops(); wrecks.RpWrecksClear(); };
        props.Cleared += () => { plainModels.RpBakeClear(); propHands.RpArmsClear(); leans.Clear(); placedProps.StopPlacing(); propFaces.Clear(); propEffects.Clear(); };
        props.Failed += propHands.RpArmsBack;
        props.Forgot += who => { propEffects.Forget(who); propFaces.Forget(who); propHands.RpForgetArms(who); };
    }

    /// <summary>Your settings have changed: written in a moment (SettingsStore.cs).</summary>
    internal void Save() {
        consents.AutoPrefsFollow();   // (a default changed: the auto pairs it wasn't changed for go along - ConsentRules.cs)
        store.Changed();
    }

    // ---- saved by name: a settings file says "GrabbySlappy.Plugin+LeashSkinLook" and "GrabbySlappy.Plugin+RpKeptMix" of what's in it. Under any other name they'd be lost

    /// <summary>One skin's look: the metal (colour, roughness, how metal, how bright its shine, a little glow), the leather.</summary>
    public sealed class LeashSkinLook {
        public Vector3 Metal;
        public float MetalRough, Metalness = 1, Shine = 1, Glow;
        public Vector3 Leather;
        public float LeatherRough = 0.65f;
        public Vector3 LeatherGlow;
        // (a Toybox toy's own colour-table rows, in place of the skin's - never saved)
        [Newtonsoft.Json.JsonIgnore, System.Text.Json.Serialization.JsonIgnore] public float[]? LeatherRow, MetalRow, PlasticRow, LiningRow;

        public LeashSkinLook Copy() => (LeashSkinLook)MemberwiseClone();
    }

    /// <summary>What's still to be paid after a card table: saved by this name too.</summary>
    public sealed class CardOwe { public string Who = string.Empty, Uid = string.Empty, Name = string.Empty, Table = string.Empty; public long Much, GilThen; public bool Mine, Sent, Apart, Theirs; public DateTime When; }   // (Table: which it's from, "board" for what's won at one; empty: written down before that was. Mine: you owe it; only on your own computer. Apart: they weren't there as it was written down, and haven't heard of it yet; Theirs: it's what their plugin says)

    /// <summary>What someone's mixed and kept: a name, how it looks, how strong.</summary>
    public sealed class RpKeptMix { public string Name = string.Empty; public Vector3 Colour; public float Strength, Wakes; }
}
