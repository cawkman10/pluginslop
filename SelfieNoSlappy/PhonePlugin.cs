using System;
using System.Linq;
using System.Numerics;
using Dalamud.Game.Command;
using Dalamud.Plugin;

namespace PhoneSelfie;

// The phone from Slappy & Grabby on its own: made, run each frame, and let go of. Nothing here talks to a server or to anybody else's plugin
// but Penumbra, on this computer, for the phone's model.
public sealed class PhonePlugin : IDalamudPlugin {
    private const string Command = "/selfie";
    private const string Original = "GrabbySlappy";   // (the plugin this comes from: both would pose the same arms)

    private readonly string settingsFile;
    private readonly Settings config;
    private readonly RenderOrder renderOrder;
    private readonly OwnObjects ownObjects;
    private readonly LooseModels looseModels;
    private readonly HeldLooks looks;
    private readonly HeldModels heldModels;
    private readonly Keys keys;
    private readonly BoneStarts bones = new();
    private readonly Pace pace = new();
    private readonly HeldFaces heldFaces = new();
    private readonly PhoneFaces phoneFaces;
    private readonly PhoneMouse phoneMouse = new();
    private readonly PhoneCollision phoneCollision = new();
    private readonly PhoneCamera phoneCamera;
    private readonly PhoneLight phoneLight;
    private readonly PhoneSnap phoneSnap;
    private readonly PhotoKey photoKey;
    private readonly PhoneCrowd phoneCrowd;
    private readonly CrowdLooks crowdLooks;
    private readonly PhoneBodies phoneBodies = new();
    private readonly PhonePoser phonePoser;
    private readonly FreeHandSign freeHand;
    private readonly Phone phone;
    private readonly PhoneToolbar phoneToolbar;
    private readonly ShutterSound shutter;
    private readonly StandardMovement movement;
    private readonly StillCamera stillCamera;
    private readonly DrawnDeltas drawnDeltas = new();
    private readonly SettingsPage settingsPage;
    private readonly FrameErrors errors = new();
    private readonly WeaponFollow weapons;
    private const double Settles = 3;      // (seconds with nothing left to do before it rests)
    private const double LentAtMost = 15;  // (...and with a weapon's files still to be given back: Penumbra may be gone)
    private volatile bool awake;           // (the phone's out, or something of it still has to be put away. Not: next to nothing runs)
    private double busyAt;
    // (made once: a new one of each, every frame, is only garbage)
    private readonly Action tickMouse, bonesStep, crowdStep, keysStep, armStep, orderStep, faceStep, peopleStep, settingsStep;
    private readonly GameLids lids = new();
    private bool stopped;

    public PhonePlugin(IDalamudPluginInterface pluginInterface) {
        pluginInterface.Create<Services>();
        settingsFile = pluginInterface.ConfigFile.FullName;
        config = Settings.Load(settingsFile, line => Log.Error(line));
        LoggingOn = config.DebugLog;
        Background.Failed = (name, ex) => Log.Error(ex, $"[background] {name}");
        PresenceStart();

        renderOrder = new RenderOrder(OnRender);
        ownObjects = new OwnObjects(Now);
        looks = new HeldLooks(config);
        looseModels = new LooseModels(ownObjects, Now, () => renderFrame, new(looks.Zone, looks.May, looks.Ready, looks.Doubt, looks.Gone, looks.Given, HeldLooks.Back, HeldLooks.Wrong));
        heldModels = new HeldModels(ownObjects, looseModels, looks);

        weapons = new WeaponFollow(ex => errors.Say("weapons", ex));
        keys = new Keys(config);
        phoneFaces = new PhoneFaces(heldFaces);
        shutter = new ShutterSound(config);
        phoneCamera = new PhoneCamera(config, way => phone!.SelfieAimedWay(way), () => { });
        var phoneShape = new PhoneShape(config);
        var phoneCaption = new PhoneCaption(config, Save);
        phoneLight = new PhoneLight(config, ownObjects);
        phoneSnap = new PhoneSnap(() => phone!.IsOut, () => phone!.ShotOnScreen(), phoneCaption, shutter.Play);
        photoKey = new PhotoKey(() => phone!.PhotoKeyOurs(), () => phone!.PhotoKeyMayKeep(), phoneSnap.Ask);
        var phoneControls = new PhoneControls(config, Save);
        phone = new Phone(config, keys, phoneFaces, phoneMouse, phoneCollision, phoneCamera, phoneShape, phoneLight, phoneCaption, phoneControls, Save, () => settingsPage!.Open);
        var hands = new HandWork();
        phonePoser = new PhonePoser(config, phone, phoneCamera, phoneShape, phoneBodies, hands, pace, heldModels, lids, bones);
        freeHand = new FreeHandSign(config, phone, phoneBodies, phoneFaces, hands, bones);
        phoneCrowd = new PhoneCrowd(config);
        unsafe {
            crowdLooks = new CrowdLooks(phoneCrowd, new() {
                Busy = phoneBodies.CrowdBusy, HipsFree = phoneBodies.PhoneHipsFree,
                TurnHips = phonePoser.TurnHips,
                TurnFace = phonePoser.FaceLens,
                TurnEyes = phonePoser.LookEyesAt,
                Forget = phoneBodies.ForgetCrowdFace,
            });
        }
        phoneToolbar = new PhoneToolbar(config, phone, phoneControls, keys, phoneCamera, phoneShape, phoneCaption, phoneLight, phoneSnap, photoKey, phoneCrowd, new PhonePoseBar(phoneFaces), new CrowdList(config, phoneCrowd, Save), Save);
        settingsPage = new SettingsPage(config, keys, phone, looks, Toggle, Save);

        movement = new StandardMovement(config, Save, WhoseSettings, () => GameConfig.UiControl.TryGet("MoveMode", out uint mode) ? mode : null, value => GameConfig.UiControl.Set("MoveMode", value), line => Log.Information(line));
        stillCamera = new StillCamera(config, Save, WhoseSettings, new(
            () => GameConfig.UiConfig.TryGet("PadMode", out uint pad) && pad != 0,
            () => GameConfig.UiControl.TryGet(StillCamera.Name, out uint its) ? its : null,
            value => GameConfig.UiControl.Set(StillCamera.Name, value)));

        tickMouse = () => { phoneMouse.On(); phoneMouse.ClicksForUs(false); phoneMouse.HandOver(); };
        bonesStep = BonesBefore;
        crowdStep = () => crowdLooks.Apply(phone.IsOut);
        keysStep = () => {
            keys.FrameStart();
            if(keys.Capturing != 0 && !phone.IsOut && !settingsPage.Open) keys.Cancel();
        };
        armStep = () => {
            foreach(var body in handBodies.Values) body.PrepareArmsAsked();
            if(phone.IsOut && SelfActor() is { } me) PrepareArmRig(me.Address);
        };
        orderStep = () => renderOrder.KeepRenderOrder(Now());
        faceStep = () => heldFaces.Apply(phone.IsOut);
        peopleStep = () => phoneCrowd.Find(phone.IsOut);
        settingsStep = GameSettings;

        SharpFonts.Start(Interface.UiBuilder, Client.ClientLanguage);
        PluginStarts.Listen();
        // (the phone's own bar goes on with the game's UI hidden: that's when a picture's taken)
        Interface.UiBuilder.DisableGposeUiHide = true;
        Interface.UiBuilder.DisableUserUiHide = true;
        Commands.AddHandler(Command, new CommandInfo(OnCommand) { HelpMessage = "Take out your phone, or put it away.\n/selfie photo → Take a picture\n/selfie hand → The phone in your other hand\n/selfie settings → Open the settings" });
        Interface.UiBuilder.OpenConfigUi += settingsPage.Toggle;
        Interface.UiBuilder.OpenMainUi += settingsPage.Toggle;
        Client.Logout += OnLogout;
        Framework.Update += OnUpdate;
        Interface.UiBuilder.Draw += OnDraw;
        WarmUp.Start(("the bone update", renderOrder.Find), ("the camera's collision", phoneCollision.Find), ("the lids", lids.Find), ("the expressions", () => heldFaces.All()));
    }

    private static double Now() => clock.Elapsed.TotalSeconds;

    // (whose the game's settings are that we lend: only with them there for sure)
    private static bool Leaving => Conditions[Dalamud.Game.ClientState.Conditions.ConditionFlag.LoggingOut];
    private static ulong WhoseSettings() => WorldSteady() || Leaving ? PhoneWorld.LocalCharacterId() : 0;

    private void Save() {
        try { config.Save(settingsFile); } catch(Exception ex) { Log.Warning($"[settings] couldn't be saved: {ex.Message}"); }
    }

    private void Toggle() {
        if(!phone.IsOut && Interface.InstalledPlugins.Any(p => p.InternalName == Original && p.IsLoaded)) {
            Chat.PrintError("[Selfie NoSlappy] Slappy & Grabby is on too, and both would move the same arm. Turn it off in /xlplugins, then try again.");
            return;
        }
        Wake();
        phone.Toggle();
    }

    private void OnCommand(string _, string arguments) {
        switch(arguments.Trim().ToLowerInvariant()) {
            case "": case "phone": Toggle(); break;
            case "photo": case "snap": if(phone.IsOut) phoneSnap.Ask(); else Chat.PrintError("[Selfie NoSlappy] Take the phone out first: /selfie"); break;
            case "hand": phone.SwapHand(); break;
            case "settings": case "config": settingsPage.Toggle(); break;
            default: Chat.Print("[Selfie NoSlappy] /selfie - the phone out or away. /selfie photo, /selfie hand, /selfie settings."); break;
        }
    }

    private void OnLogout(int type, int code) {
        PutAway();
        Presence.ForgetAll();
    }
    private void PutAway() { phone.PutAway(); freeHand.Forget(); }

    // ------------------------------------------------------------------ at work, or at rest

    private void Wake() { busyAt = Now(); awake = true; }

    /// <summary>The phone's away and all of it settled for a few seconds: at rest from here on, and what was kept of people who've gone is let go of.</summary>
    private void RestWhenDone() {
        var now = Now();
        if(phone.IsOut || phoneBodies.Holders.Count > 0 || freeHand.Up || crowdLooks.Any || heldFaces.Holding || phoneSnap.Busy || looseModels.LooseAny || ownObjects.Retired > 0) busyAt = now;
        if(now - busyAt < (looseModels.AnyLent ? LentAtMost : Settles)) return;
        awake = false;
        Presence.ForgetGone();
    }

    // ------------------------------------------------------------------ the frame

    /// <summary>(Before the game's own update.)</summary>
    private void OnUpdate(Dalamud.Plugin.Services.IFramework framework) {
        if(stopped || !awake) return;
        Presence.Begin("the tick");
        errors.Try("models", looseModels.UpdateLoose);
        errors.Try("mouse", tickMouse);
        errors.Try("photo key", photoKey.Tick);
    }

    /// <summary>The game's bone update. Nothing of ours gets out of here, and the game's own part runs once whatever happens to ours.</summary>
    private nint OnRender(GameHook<RenderOrder.RenderDelegate> hook, nint a1, nint a2, nint a3, int a4) {
        if(stopped || !awake) return hook.Original!(a1, a2, a3, a4);
        BeginBoneUpdate();
        try {
            errors.Try("bones", bonesStep);
            var result = hook.Original!(a1, a2, a3, a4);
            errors.Try("bones as drawn", PosedBones.Drawn);
            return result;
        } finally { EndBoneUpdate(); }
    }

    private void BonesBefore() {
        renderOrder.LookAtRenderOrder();
        Presence.Begin("the bone update");
        if(!WorldSteady()) return;
        BoneUpdate();
        LooseModels.LoosePosedNone();
        FrameTime.Next();
        pace.Step(lastDt);
        bones.ClearPosed();
        errors.Try("weapons noted", weapons.Note);
        errors.Try("phone in hand", phonePoser.ApplyPhones);
        errors.Try("crowd", crowdStep);
        errors.Try("sign", freeHand.Apply);
        errors.Try("weapons", weapons.Follow);
        errors.Try("models put away", looseModels.LooseUnposed);
    }

    private void OnDraw() {
        if(stopped) return;
        if(PluginStarts.Penumbra()) looks.PenumbraStarted();
        errors.Try("game settings", settingsStep);   // (put back a moment after the phone, or once you're logged in again)
        if(!awake && !settingsPage.Open) return;
        errors.Try("keys", keysStep);
        if(awake) {
            Presence.Begin("the windows");
            var view = Dalamud.Bindings.ImGui.ImGui.GetMainViewport();
            Unseen.Screen(view.Pos, view.Size);
            errors.Try("as drawn", drawnDeltas.Update);
            errors.Try("arm", armStep);
            errors.Try("render order", orderStep);
            errors.Try("expression", faceStep);
            errors.Try("people", peopleStep);
            errors.Try("phone", phone.Update);
        }
        if(!GameGui.GameUiHidden) errors.TryDrawing("settings", settingsPage.Draw);
        if(!awake) return;
        if(!errors.TryDrawing("phone screen", phoneToolbar.Draw)) PutAway();
        RestWhenDone();
    }

    private void GameSettings() {
        if(Leaving) { SettingsBack(); return; }
        movement.Tick(Now(), phone.IsOut && config.StandardWhilePhone ? StandardWhy.Phone : StandardWhy.None);
        stillCamera.Tick(Now(), phone.IsOut);
    }
    private void SettingsBack() {
        try { movement.GiveBack(); } finally { stillCamera.GiveBack(); }
    }

    // ------------------------------------------------------------------ let go of

    public void Dispose() {
        void Do(string what, Action work) { try { work(); } catch(Exception ex) { Log.Warning($"[unload] {what}: {ex}"); } }
        Do("commands", () => Commands.RemoveHandler(Command));
        Do("events", () => {
            Interface.UiBuilder.OpenConfigUi -= settingsPage.Toggle;
            Interface.UiBuilder.OpenMainUi -= settingsPage.Toggle;
            Client.Logout -= OnLogout;
        });
        Do("hooks", GameHooks.Close);
        Do("background", Background.Close);
        Do("phone", PutAway);
        Do("expression", () => Framework.RunOnFrameworkThread(heldFaces.Release).Wait(2000));
        Do("game settings", () => Framework.RunOnFrameworkThread(SettingsBack).Wait(2000));
        Do("objects", ownObjects.AllGo);
        Do("models", () => heldModels.End(phoneLight.Lit, phoneLight.Off));
        stopped = true;
        Do("bones", renderOrder.UnhookRender);
        Do("collision", phoneCollision.Off);
        Do("camera", phoneCamera.Off);
        Do("snap", phoneSnap.Off);
        Do("mouse", phoneMouse.Off);
        Do("frame", () => { Interface.UiBuilder.Draw -= OnDraw; Framework.Update -= OnUpdate; });
        Do("fonts", SharpFonts.Stop);
        Do("plugins", PluginStarts.Unlisten);
        Do("shutter", shutter.Dispose);
        Do("settings", Save);
        Do("bodies", LooseModels.LooseBodiesGone);
        Do("background left", () => { if(Background.Left(TimeSpan.FromSeconds(5)) is { Length: > 0 } left) Log.Warning($"[unload] still at work: {string.Join(", ", left)}"); });
        Do("hooks left", GameHooks.GiveBackLeft);
        Do("what was kept", Presence.ForgetAll);
    }
}

/// <summary>Each part of the frame on its own: one that fails says so now and then, and the others go on.</summary>
internal sealed class FrameErrors {
    private readonly System.Collections.Generic.Dictionary<string, long> said = new();

    internal bool Try(string what, Action work) {
        try { work(); return true; } catch(Exception ex) { Say(what, ex); return false; }
    }

    /// <summary>The same for what draws: what it had open is shut again.</summary>
    internal bool TryDrawing(string what, Action work) {
        var was = UiTidy.Now();
        if(Try(what, work)) return true;
        UiTidy.Back(was);
        return false;
    }

    internal void Say(string what, Exception ex) {
        var now = Environment.TickCount64;
        if(said.TryGetValue(what, out var last) && now - last <= 30_000) return;
        said[what] = now;
        Log.Error(ex, $"{what} failed");
    }
}

internal static class PhoneWorld {
    internal static unsafe ulong LocalCharacterId() {
        if(Objects.LocalPlayer == null) return 0;
        var state = FFXIVClientStructs.FFXIV.Client.Game.UI.PlayerState.Instance();
        return state != null && state->IsLoaded ? state->ContentId : 0;
    }
}
