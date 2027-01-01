using System;
using Dalamud.Interface;

namespace GrabbySlappy;

internal sealed partial class OptionsWindow {
    private enum Page { Favorites, General, Interface, Keybinds, Hands, Permissions, Sound, Dependencies, Diagnostics }
    private static readonly (Page Page, string Chapter, string Label, FontAwesomeIcon Icon)[] Pages = {
        (Page.Favorites, "", "Favorites", FontAwesomeIcon.Star),
        (Page.General, "Basics", "General", FontAwesomeIcon.Cog),
        (Page.Interface, "Basics", "Interface", FontAwesomeIcon.Desktop),
        (Page.Keybinds, "Basics", "Keybinds", FontAwesomeIcon.Keyboard),
        (Page.Sound, "Basics", "Sound", FontAwesomeIcon.VolumeUp),
        (Page.Hands, "With others", "Hands", FontAwesomeIcon.HandPaper),
        (Page.Permissions, "With others", "Permissions", FontAwesomeIcon.UserShield),
        (Page.Dependencies, "Help", "Other plugins", FontAwesomeIcon.PuzzlePiece),
        (Page.Diagnostics, "Help", "Diagnostics", FontAwesomeIcon.Bug),
    };
    private static (Page Page, string Chapter, string Label, FontAwesomeIcon Icon) Info(Page page) => Array.Find(Pages, p => p.Page == page);

    private enum Control { Toggle, Jobs, Huds, Slider, Permission, Touch, Display, Binding, Editor, Colour, Choice }
    private sealed record Option(Page Page, string Group, string Id, string Title, string Description, string Keywords,
        Func<Settings, float>? Read = null, Action<Settings, float>? Write = null, Control Kind = Control.Toggle,
        float Min = 0, float Max = 1, string Format = "", string Tip = "", string Warning = "",
        Func<Settings, string?>? Requires = null, KeyList.Row? Key = null, Tint? Colour = null, string[]? Choices = null, Func<Settings, bool>? Shown = null) {
        internal string Index { get; } = $"{Page} {Group} {Title} {Description} {Keywords} {Tip} {Warning}";
        internal string Heading { get; } = $"{Page}  /  {Group}";
    }

    private delegate ref bool Flag(Settings settings);
    private delegate ref System.Numerics.Vector3 Tint(Settings settings);

    private static Option Binding(KeyList.Row key, string group, string label, string description) =>
        new(Page.Keybinds,group,key.Id,label,description,"keyboard hotkey shortcut mouse",
            c=>key.Field(c),(c,v)=>key.Field(c)=(int)v,Control.Binding,Key:key);

    private static Option Toggle(Page page, string group, string id, string label, string description, string tags, Flag field,
        string tip = "", string warning = "", Func<Settings, string?>? requires = null) =>
        new(page, group, id, label, description, tags, c => field(c) ? 1 : 0, (c,v) => field(c) = v != 0,
            Control.Toggle, Tip: tip, Warning: warning, Requires: requires);

    private static Option PreviewColour(string id, string label, string description, Tint field) =>
        new(Page.Hands, "Preview", id, label, description, "hand preview ghost color hue red blue", Kind: Control.Colour,
            Requires: c => !c.DrawInPicture ? PictureNeeded : c.ShowHandPreview || c.ShowPosePreview ? null : "Turn on a hand preview first.", Colour: field);

    private const string PictureNeeded = "Enable Draw in the game's picture.";

    private const string PermissionTags = "sync pair auto accept allow ask deny block";
    private const string AutoPairsFollow = " For an auto-pair, what's set the same as here isn't kept as a choice of its own: it changes with this.";

    /// <summary>One nobody's asked about: allowed or not.</summary>
    private static Option Unasked(string id, string label, string description, string tags, Func<Settings, bool> allowed, Action<Settings, bool> allow) =>
        new(Page.Permissions, "Default permissions", id, label, description, PermissionTags + " " + tags,
            c => allowed(c) ? 0 : 2, (c,v) => allow(c, v == 0), Control.Touch,
            Tip: description + " There is no request prompt for this." + AutoPairsFollow);

    private static string? HeadRequired(Settings c) => c.PovHead ? null : "Enable Hide head in first person.";
    private void FindSettings(string query) {
        matches.Clear();
        if(query.Length == 0) return;
        var words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach(var option in Catalog)
            if(Matches(option.Index, words)) matches.Add(option);
    }

    private static bool Matches(string index, string[] words) {
        foreach(var word in words)
            if(!index.Contains(word, StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }

    private static readonly Option EmoteOption = new(Page.Permissions, "Default permissions", "PairEmotes", "Pair Emotes",
        "Respond to incoming pair emote invitations.", "signs gestures auto join invite allow ask deny block",
        c => (int)c.PairEmotes, (c,v) => c.PairEmotes = (Settings.EmotePolicy)(int)v, Control.Permission,
        Tip: "Allow joins automatically when your hands are free. Ask shows a request. Deny declines silently. Individual permissions take priority.");

    private static readonly Option[] Catalog = {
        Toggle(Page.General, "Plugin", "Enabled", "Enable plugin", "Off: everything is put away and sync disconnects.", "on off pause", c => ref c.Enabled,
            "Always off in combat and PvP."),
        Toggle(Page.General, "Plugin", "InGpose", "Allow in GPose", "Signs, props, faces and the phone keep working in Group Pose.", "camera photo", c => ref c.InGpose),
        Toggle(Page.General, "Plugin", "InDuty", "Allow in duties", "Outside combat.", "dungeon instance", c => ref c.InDuty,
            ""),
        Toggle(Page.Interface, "Game interface", "ServerInfoBar", "Server info bar", "Show nearby pairs in the game’s server bar.", "dtr online count sync", c => ref c.ServerInfoBar,
            "Click the entry to open or close the main window."),
        Toggle(Page.Interface, "Statuses", "ShowStatuses", "Show pairs' statuses", "Show the status a pair picked over their name.", "nameplate name plate afk status line", c => ref c.ShowStatuses,
            "Your own is always shown. Pick one with Status in the main window."),
        new(Page.Interface, "Game interface", "RpGameKeyboard", "Minigame keyboard layout",
            "Auto follows Windows. Choose QWERTY (WASD) or AZERTY (ZQSD) to fix the race controls and hints.",
            "keyboard layout minigames kart race keys fight movement qwerty azerty wasd zqsd",
            c => c.RpGameKeyboard is 1 or 2 ? c.RpGameKeyboard : 0, (c,v) => c.RpGameKeyboard = (int)v,
            Control.Choice, Choices: new[] { "Auto", "QWERTY", "AZERTY" }),
        Toggle(Page.Interface, "Game interface", "RpGameHidesHud", "Hide the game's bars while playing", "Health, targets and hot bars are out of the way while you race or sit at a table. Never the chat.", "games hud ui race kart pool poker chess minigame", c => ref c.RpGameHidesHud),
        Toggle(Page.Interface, "First person", "PovHead", "Hide head in first person", "Hide your own head, hair and hat locally.", "pov+ camera", c => ref c.PovHead,
            "Shrinks and lowers the head on your screen only.", "Parts of your head may still be visible with POV+."),
        new(Page.Interface, "First person", "PovHeadSink", "Head offset", "Move the head down in first person.", "camera pov", c=>c.PovHeadSink,(c,v)=>c.PovHeadSink=v,
            Control.Slider,-50,100,"%.0f cm", Requires:HeadRequired),
        new(Page.Interface, "First person", "PovHeadSize", "Head size", "", "camera pov", c=>c.PovHeadSize,(c,v)=>c.PovHeadSize=v,
            Control.Slider,1,100,"%.0f%%", Requires:HeadRequired),
        Toggle(Page.Interface, "RP Props", "RpBubble", "Prop bubble", "A small bubble for whatever you're holding. Click to use it, hover for more, drag to move it, scroll to size it.", "rp drink smoke cigarette button heart", c=>ref c.RpBubble),
        Toggle(Page.Interface, "RP Props", "RpLoose", "Light models", "Props and the phone. Room for more at once. Turn off if they don't show.", "rp prop model weapon character slot invisible toy leash phone liquid", c=>ref c.RpLoose),
        Toggle(Page.Interface, "RP Props", "FetchPropsAhead", "Download props ahead", "Off: each one the first time you or someone near you uses it.", "rp prop model download fetch internet data github", c=>ref c.FetchPropsAhead),
        Toggle(Page.Interface, "RP Props", "FetchBubble", "Download bubble", "Shows when props are being downloaded. Drag to move it.", "rp prop model download progress fetch", c=>ref c.FetchBubble),
        new(Page.Interface, "RP Props", "RpBubbleScale", "Bubble size", "Or scroll with the mouse on it.", "rp prop", c=>c.RpBubbleScale,(c,v)=>c.RpBubbleScale=v,
            Control.Slider,BubbleLeast,BubbleMost,"%.2fx", Requires:c=>c.RpBubble ? null : "Enable Prop bubble."),
        new(Page.Interface, "RP Props", "RpBubbleOpacity", "Bubble opacity", "", "rp prop transparent", c=>c.RpBubbleOpacity,(c,v)=>c.RpBubbleOpacity=v,
            Control.Slider,.1f,1,"%.2f", Requires:c=>c.RpBubble ? null : "Enable Prop bubble."),
        Toggle(Page.General, "Plugin", "ChatMuted", "Mute chat messages", "Hide plugin messages except command help.", "quiet silence", c=>ref c.ChatMuted),
        Toggle(Page.General, "Performance", "SkipHidden", "Leave out people behind walls", "Pairs you can't see behind a wall or on another floor aren't posed.", "performance fps crowd hidden wall floor occlusion", c => ref c.SkipHidden,
            "Being tried out."),
        new(Page.Keybinds,"Availability","Keys","Jobs","Choose which jobs can use shortcuts.", "hotkeys jobs conditions", Kind:Control.Jobs),
        new(Page.Keybinds,"Availability","KeybindHuds","HUD layouts","No selection allows every layout.", "hotkeys conditions hud", c=>c.KeybindHuds,(c,v)=>c.KeybindHuds=(int)v,Control.Huds),
        Toggle(Page.Keybinds,"Availability","KeybindNoWeapon","Require a sheathed weapon","Disable shortcuts when your weapon is drawn.","hotkeys",c=>ref c.KeybindNoWeapon),
        Toggle(Page.Keybinds,"Availability","OverrideGameKeybinds","Override game keybinds","Keep assigned keys from triggering game actions.","modifier conflict shortcuts",c=>ref c.OverrideGameKeybinds,KeyConditions.OverrideGameKeybindsTip),
        Binding(KeyList.LeftHand,"Hands","Left hand","Slaps or grabs with your left hand while the grab key is held."),
        Binding(KeyList.RightHand,"Hands","Right hand","The same with your right hand."),
        Binding(KeyList.Grab,"Hands","Grab key","Hold it, then click somebody to slap, or hold the mouse button to put a hand on them. On a wall or a table it leans there."),
        Binding(KeyList.HandLock,"Hands","Hand lock","Your hands stay where they are after you let go of the mouse. Press again to take them off."),
        Binding(KeyList.LetGo,"Hands","Let go","Takes your hands off everybody and everything."),
        Binding(KeyList.Crouch,"Body","Crouch","Use with the scroll wheel."),
        Binding(KeyList.Props,"Other","Interact with props","Hold to click props in the world. Not set: they always react to the mouse."),
        Binding(KeyList.PhoneAim,"Other","Aim selfie camera","Hold to aim. Tap to face yourself."),
        Toggle(Page.Hands,"Hands","TouchPeople","Slap and grab people","Grab key + click: a slap. Held down: your hand stays on them and follows the mouse, and a tail comes along.", "touch hand grab slap people pair npc tail ear hair shoulder",c=>ref c.TouchPeople,
            "Your pairs and NPCs. Over the bust and the pelvis your hand only hovers, on anybody.",requires:c=>null),
        Toggle(Page.Hands,"Hands","GrabObjects","Hands on walls and tables","Lean your hands on walls, tables and other things around you. Crouch key + scroll wheel: bend over it. Hover your feet or knees there to pose your legs.", "surface wall table furniture lean touch rail",c=>ref c.GrabObjects),
        Toggle(Page.Hands,"Together","WalkWhenHolding","Walk slowly together","Walk, not run, while you hold hands or carry someone.", "hold hands carry slow walk run pace lead",c=>ref c.WalkWhenHolding),
        Toggle(Page.Hands,"Preview","DrawInPicture","Draw in the game's picture","Hand previews, smoke, pours and the drunk or high screen. Turn it off if the game crashes with them.", "overlay gpu graphics card crash ghost smoke pour drunk high directx",c=>ref c.DrawInPicture,
            tip:"Off, or with both previews off: hands on walls and tables and props you put down go by the game's collision, which is less exact."),
        Toggle(Page.Hands,"Preview","ShowHandPreview","Hand preview","Shows where your hand would land on a wall or a table.", "ghost hover slap gpu graphics card",c=>ref c.ShowHandPreview,
            warning:"Higher performance cost. Still in development.",requires:c=>!c.DrawInPicture ? PictureNeeded : null),
        Toggle(Page.Hands,"Preview","ShowPosePreview","Hand preview for pose adjust","Highlights a sign's hand on hover so you can drag it. When off, shows a circle instead.", "ghost hover sign toy hand handle circle edit pose gpu",c=>ref c.ShowPosePreview,
            warning:"Still in development.",requires:c=>c.DrawInPicture ? null : PictureNeeded),
        PreviewColour("HandPreviewColor","Preview color","",c=>ref c.HandPreviewColor),
        PreviewColour("HandPreviewFarColor","Out of reach color","The preview pulses in this color.",c=>ref c.HandPreviewFarColor),
        new(Page.Permissions,"Requests","ConsentNotifications","Permission requests","Closing a toast declines the request.", "notifications toast centered window popup",
            c=>(int)c.ConsentNotifications,(c,v)=>c.ConsentNotifications=(Settings.ConsentDisplay)(int)v,Control.Display),
        EmoteOption,
        Unasked("Touch","Touch","Others can put a hand on you or slap you. Over the bust and the pelvis hands only hover.","hands grab slap",c=>c.DefTouchOk,(c,v)=>c.DefTouchOk=v),
        Unasked("HandsOk","Hold hands","Anyone you pair with can take your hand and lead you by it. Off: you're asked each time.","hand in hand walk together lead pull",c=>c.DefHandsOk,(c,v)=>c.DefHandsOk=v),
        Unasked("CarryOk","Carry","Anyone you pair with can pick you up. Off: you're asked each time.","carried pick up bridal piggyback",c=>c.DefCarryOk,(c,v)=>c.DefCarryOk=v),
        Unasked("Throws","Thrown items","Get hit by things others throw.","props throw knock back",c=>c.DefThrows,(c,v)=>c.DefThrows=v),
        Toggle(Page.Sound,"Effects","RpSounds","RP Props","Lighters, bottles opened, drinks poured, bites, balls and darts.", "smoke lighter cigarette bottle can pour bite vape straw dart ball glass rp audio mute",c=>ref c.RpSounds),
        new(Page.Sound,"Playback","SoundVolume","Volume","Relative to the game’s sound effects volume.", "audio mute",c=>c.SoundVolume*100,(c,v)=>c.SoundVolume=v/100,
            Control.Slider,0,200,"%.0f%%",Tip:"When the game mutes background audio, the plugin does too."),
        new(Page.Sound,"Playback","SoundDistance","Hearing distance","Sounds fade with distance from the camera.", "audio range",c=>c.SoundDistance,(c,v)=>c.SoundDistance=v,
            Control.Slider,5,35,"%.0f m"),
        new(Page.Dependencies,"Other plugins","Dependencies","Plugins this one works with","All are optional. Without a plugin, only its features are unavailable.",
            "installed plappy penumbra glamourer customize+ simple heels simpleheels honorific",Kind:Control.Editor),
        new(Page.Diagnostics,"Support","SupportLog","Support log","What the plugin did in your last three sessions, for a bug report.",
            "diagnostics crash bug report error file folder save send debug",Kind:Control.Editor),
    };
}
