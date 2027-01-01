using System.Collections.Generic;
using System;
using Dalamud.Configuration;
using Dalamud.Game.ClientState.Keys;

namespace GrabbySlappy;

/// <summary>Persisted plugin configuration holding feature toggles, keybinds, consent defaults, sync, RP props, and DPS settings.</summary>
[Serializable]
public sealed class Settings : IPluginConfiguration {

    public int Version { get; set; } = 51;
    public bool Enabled = true;
    public bool InGpose = true, InDuty = false;   // also works in GPose / in duties (never in combat)
    public int Key = (int)VirtualKey.MENU;      // hold this to grab / slap (Alt to start). 0 = not set
    public int GroupKey = (int)VirtualKey.CONTROL; // hold this instead to grab / slap both cheeks or both breasts at once. 0 = not set
    public int HandLockKey = (int)VirtualKey.L;                     // press: your hands stay where they hold (again: let go). 0 = not set
    public bool ChatMuted;                      // the plugin's own chat lines off (General tab: Turn off Slappy chat messages)
    public bool DebugLog;                       // logging on (/slappy debug, or the dev window) - off by default: nothing logged but errors
    public bool PerfLog;                        // (dev) the time each step takes, logged every few seconds
    public bool LegacyWasOn;                    // (legacy movement switched to standard while following - to put back)
    public List<ulong> LegacyWasOnOf = new();   // (...whose: each character's content id. Empty with it on: an older version's, it didn't say)
    public Dictionary<ulong, uint> CameraFollowWas = new();   // ("Standard Type Camera Auto-adjustment" on Never while we move you - yours, to put back, by character)
    public bool LeadStrangersTest;             // (test, dev only) another player who isn't synced: led / leashed on your screen too, held and placed like a real pair
    public int LetGoKey;                        // press: every hand lets go, no walking together (pairs holding yours let go too)
    // what someone you haven't set anything for starts with (the cog's Consent tab): asked each time unless ticked - grabs and slaps shown unless unticked
    public bool DefHandsOk, DefLeashOk, DefCarryOk, DefKissOk, DefUndressOk, DefDpsOk;
    public bool DefTouchOk = true;
    public int MinionWay;                       // (your minion: 0 in your arms, 1 on your head. Minions.cs)
    public float MinionUp, MinionOut, MinionTurn;   // (...moved and turned from there: metres, radians)
    public float MinionLeftUp, MinionLeftSide, MinionRightUp, MinionRightSide;   // (...and each hand on it: metres up, out to its own side)
    public bool WalkWhenHolding = true;         // (hand in hand, or carrying somebody: at a walk)
    public bool? DefThrowOk, DefFluidsOk;     // (thrown items, 18+ fluids - null: as Touch, which was all three once. Put in as it loads: ConsentRules.cs)
    internal bool DefThrows { get => DefThrowOk ?? DefTouchOk; set => DefThrowOk = value; }
    internal bool DefFluids { get => DefFluidsOk ?? DefTouchOk; set => DefFluidsOk = value; }
    public enum EmotePolicy { Allow, Ask, Deny }
    public EmotePolicy PairEmotes = EmotePolicy.Ask;
    public enum ConsentDisplay { DalamudToast, CenteredWindow }
    public ConsentDisplay ConsentNotifications = ConsentDisplay.DalamudToast;
    public int ConsentSound = 5;              // (the game's chat sound <se.N> as a request comes in - 0: none)
    public bool ShowHandPreview = true;         // (a ghost of your hand where a grab or slap would land)
    public Dictionary<string, float[]>? RpEdits;   // (RP props: how you've moved the hand that holds each - by prop and hand)
    public Dictionary<string, string>? RpDyes;   // (RP props: a bag's four colours, by its kind)
    public Dictionary<string, int>? RpPoses;      // (RP props: how a cigarette, a joint are held)
    public float RpHead = 1, RpWears = 1;         // (a drink: how fast it goes to your head, how fast it wears off - 0: never)
    public bool RpTumble = true;  // (props have weight: dropped, thrown, lifted; walked into, they go flying. RpTumble.cs)
    public bool RpPassOut = true;                // (too much, and you pass out: RpPassOut.cs)
    public float RpScreenOut = 1;   // (the first: not asked any more, it's a minute. How dark it gets)
    public bool RpTipsyBody = true, RpTipsyWalk = true;   // (drunk, high: the body shows it, the walk too)
    public float RpScreenDrunk = 1, RpScreenHigh = 1;     // (...and your own screen: how much)
    public int RpTab;                             // (the RP Props window: which tab)
    public Dictionary<string, bool> RpSections = new();   // (...which of its sections are open, by their names)
    public bool RpCaffeineBody = true;            // (too much caffeine: the body jitters. RpJittery.cs)
    public float RpScreenCaffeine = 1; public int RpCaffeineLooks = 127;   // (...and your own screen: how much, and which of its looks)
    public bool RpScreenCalm;                     // (...without anything on it moving about)
    public bool RpEarsOn = true, RpEarsAll = true; public float RpEars = 1;   // (...and your own ears: at all, the game's sounds too; how much. RpEars.cs. All: "RpEarsGame" in 0.1.1931, off there as it came)
    public List<Plugin.RpKeptMix> RpMixes = new();        // (drinks of your own: mixed and kept)
    public HashSet<string> RpFedBy = new();      // (...whose you take without being asked, by their sync codes)
    public bool RpFedAsks;                        // (the original's "just let them", brought over from there, put back to asking: once)
    public int RpFed;                             // (a sip, a puff out of a pair's hand: 0 you're asked, 1 they may, 2 never. RpFeed.cs)
    public bool RpLetIn = true;                   // (what you smoke, the glass you hold: your pairs may light it, pour into it. RpSharing.cs)
    public float RpBurnsFor = 6, RpTossStays = 6;  // (smokes that burn down: how long, in minutes; how long a tossed one lies there. RpTossing.cs)
    public bool RpTossSpent, RpRealSmokes;         // (...tossed by itself once it's burnt down; the ones out of a pack too)
    public bool RpShare = true;                   // (what you put down: your pairs may take it up)
    public int RpPoolEye;                         // (pool: 1 along the cue, 2 from above, 3 on the plan; 0, never picked: from above. PoolTablesPlay.cs)
    public bool RpPoolHides = true;               // (whoever isn't in the game and walks into the table: not seen. PoolTablesHide.cs)
    public bool RpPoolWalks = true;               // (no longer used: you always walk to your shot)
    public bool RpPoolLeft;                       // (...played left-handed)
    public System.Numerics.Vector2 RpPoolAt = new(-1, -1);
    public bool RpCardHosted, RpWheelHosted, RpCardEye, RpCardAbove, RpCardWalks = true, RpCardPlayers = true;   // (card tables: you deal at poker; through your own eyes; to your seat by itself)
    public float RpPoolSize = 1;                // (...a pool)
    public bool SkipHidden;                     // (whoever's behind a wall isn't posed: HiddenPeople.cs. Off till it's been tried out)
    public bool RpRooms = true;                 // (under water, in steam: seen on your own screen)
    public bool RpWetSkin = true;               // (wet skin out of the water, sweat in a sauna)
    public Dictionary<string, float>? RpSizes;  // (what else there is to put up, by its type: 1 to 2)
    public int RpSaunaWalls;                    // (a sauna's walls, on your own screen: 0 out of the way while you're sat in it, 1 always, 2 never)
    public float RpTubSize = 1;                 // (how big a hot tub of yours comes: 1 to 2)
    public float RpCardSize = 1, RpBoardSize = 1;   // (how big a card table or a wheel, a board of yours comes: 1 to 2, TableSizing.cs)
    public long RpCardMin = 1_000_000, RpCardMost, RpCardBig, RpCardBank;
    public int RpCardSecs;                        // (how long a turn or the betting may take; 0: as long as that game usually gives, over 45: no limit)
    public int RpCardPace, RpCardPlays; public List<string>? RpCardDares; public bool RpJackSurrender, RpJackInsure;   // (how fast it goes on: CardPace; for gil, for dares, for both; the dares, none yet: the usual ones; blackjack's rules that not every table has)
    public System.Numerics.Vector2 RpCardAt = new(-1, -1);
    public List<Plugin.CardOwe>? RpCardOwed;      // (what's still to be paid: only here)
    public float RpCuffUp, RpCuffOut, RpCuffApart;      // (handcuffs: how high, how far out, how far apart the wrists are)
    public int RpSitPose;                              // (which of the game's ways of sitting: at a table, on a chair of ours)
    public int RpBoardGame, RpBoardRules, RpBoardMinutes, RpBoardPlus; public long RpBoardStake; public bool RpBoardFlat = true, RpBoardEye, RpBoardAbove, RpBoardMustTake;   // (chess, checkers: which, by what rules, the clock, what for; the board on the screen, where)
    public int RpGameKeyboard; // Minigame keys: 0 follows Windows, 1 QWERTY, 2 AZERTY.
    public int RpRaceLaps = 3, RpRacePace = 0, RpRaceKart = -1, RpRaceSeen; public bool RpRaceThings = true; public float RpRaceHead = 3.2f, RpRaceSize = .5f, RpRaceLift = .45f; public Dictionary<string, float>? RpRaceBests; public Dictionary<string, System.Numerics.Vector3>? RpGameViews; public bool RpGameHelp = true; public List<string>? RpKeysHidden; public int RpJackSplit, RpJackCharlie; public bool RpGameHidesHud = true;   // (the little race tracks)
    public bool RpFire = true, RpFireLight = true, RpFireSoft;   // (fireworks: drawn; lighting up what's round them; softer flashes)
    public Dictionary<string, int[]>? RpFireSets;   // (...how each kind was last set: which, its two colours, how high)
    public bool RpBubble = true;                  // (the little bubble for what you hold: PropBubble.cs)
    public bool RpLoose = true;                                  // (the props' models with no character to them: RpWeapon.cs)
    public bool FetchPropsAhead = true, FetchBubble = true;      // (props' models: downloaded before anybody uses them, and a bubble that says so: PropFetch.cs)
    public System.Numerics.Vector2 FetchBubbleAt = new(-1, -1);  // (...where it was left; -1: not moved yet)
    public float RpBubbleScale = 1, RpBubbleOpacity = 1;
    public System.Numerics.Vector2 RpBubbleAt = new(-1, -1);      // (...where it was left; -1: not placed yet)
    public bool RpIce = true;                     // (a glass taken out that comes with ice: with it)
    public float RpLipAt, RpLollyAt;              // (...and where in the lips: 0 their middle, 1 the left corner, -1 the right. The other: a lollipop)
    public bool RpSmoke = true;                 // (RP props: smoke off a cigarette, blown out, a vape's - and a fizzy drink's bubbles: PropSmoke.cs)
    public float RpPuffs = .5f;                 // (RP props: how often one that's puffed on by itself is: 1 as it was, .5 as people really do)
    public float RpLife = 1;                    // (RP props: how much a hand that only holds one moves by itself, 0 to 2)
    public bool ShowPosePreview = true;         // (a sign's or a toy's hand lit itself, to move it by - HandleGhost.cs; off: a circle)
    public bool DrawInPicture = true;           // (all of ours that's drawn in the game's picture: previews, smoke, pours, the drunk screen - OverlayGate.cs)
    public System.Numerics.Vector3 HandPreviewColor = new(0.28f, 0.65f, 0.88f);      // (the preview's colour)
    public System.Numerics.Vector3 HandPreviewFarColor = new(0.95f, 0.24f, 0.2f);    // (...and out of your arm's reach)
    public bool SurfaceSkin = true;            // (Dev) pick, land and keep out on the mesh's triangles rather than the skin's points
    public bool MeasuredSpots = true;          // (settings: Fit to each body) the breasts, butt, nipples, openings, shaft, tail and ears as APE measures them on the body (MeasuredBodies.cs)
    // grab with hands: your character reaches out with a hand (out of reach: the normal grab)
    public bool UseHands = true;
    public bool TouchPeople = true;   // (a hand on somebody, a slap: TouchPicker.cs)
    public bool GrabObjects = true;   // (a hand on walls, tables, whatever's there: LeanPicker.cs)
    public bool GrabTwist = true; // (the upper body turns toward someone held off to the side / behind)
    // the thumb (all grips): where it points before it's curled onto the skin, and how it bends
    public float ThumbSpread, ThumbLift, ThumbTwist, ThumbHinge;   // degrees
    public float ThumbBaseBend = 20f;          // degrees at full curl                      // if the elbow bends backwards (a skeleton set up the other way)
    public bool MoreArmExamples = true;         // the elbow: the worked-out example arms used too, where no posed one is near (hips, thighs, shoulders from the side...)
    public bool PenisAdaptiveGrip = true;      // the penis grip made for where the arm comes from (else the one grip from the animation)
    public bool SnapToSkin = true;             // hands: palm onto the real skin (read from the models), fingers curl till they touch it
    public bool WrapFingers = true;            // penis grip: fingers bend to touch the tube (off: just the animation's grip)                // measured from the model: how snug (the wheel sets it)         // the tube the hand wraps round the penis (radius, metres; the wheel sets it)
    public float ThumbOpen = 1f;               // penis grip: how far the thumb swings out as the grip loosens
    public bool FlipPalm;                       // if the palm faces the wrong way
    public float ClickTime = 0.18f;             // a press shorter than this is a slap, longer is a grab
    // sync: pairs see each other's grabs (through the Slappy & Grabby server)
    public bool CancelArmChanges = true;        // while a hand grabs: undo Customize+ & co's changes on that arm (drawn as posed)
    public bool KeepNpcsInView = true;          // a led NPC: a copy on your screen walks with you (never drops out of range)
    public List<uint> KeybindJobs = new();      // the keys only work on these jobs (none: all of them)
    public int KeybindHuds;                     // ...only in these HUD layouts (a bit each, 1 to 4; none: any)
    public bool KeybindNoWeapon;                // ...never with your weapon drawn
    public bool OverrideGameKeybinds;           // our keys (not mouse buttons or modifiers) don't reach the game
    public int LeftHandKey = 0x01, RightHandKey = 0x02;   // which button is which hand's (grab / slap): the left and the right mouse button, unless changed
    public float[] DangleStrength = { 0.5f, 0.6f, 1f, 1f, 1f, 0.7f, 0.7f, 0.6f, 0.6f, 0.5f, 0.8f };   // ...how limp each one is (arms, legs, -, torso, hips, penis, head, hands, fingers, feet, tail: 0 to 2)
    public int DangleStyle;                     // loose limbs: how they move (Dangle.cs LooseStyles - 0 Floaty, 1 Classic...)
    public System.Numerics.Vector3 LipsOffset;               // (your lips moved off where they're found: clicked - the head's own axes)
    public bool LipsOffsetSet;
    public bool PermaDangle;                    // (the loose limbs stay on - STOP ALL doesn't take them off)
    public int DangleParts;                     // loose limbs on yourself (/slappy dangle): arms 1, legs 2, torso 8, hips 16, penis 32, head 64, hands 128, fingers 256, feet 512, tail 1024
    public int DangleNoLeft, DangleNoRight;     // ...of those with two (arms, hands, fingers, legs, feet): the left one, the right one left out
    public bool DangleNpcs;                     // ...and on the NPCs near the camera - cutscene actors too
    public int CrouchKey;                       // held: the mouse wheel takes you down and back up (Crouch.cs). 0 = not set
    public float LeashGripCurl = 55f;           // the fingers curled on that much tighter round the strap (degrees)
    public float LeashThumbCurl = -16f;                // ...and the thumb curled on in over the fingers (degrees; negative: out)
    public bool LeashVanillaTest;              // (dev test: the leash's stand-in left a plain Wind-Up Leviathan - none of our files)
    public PhonePose PhoneMe = PhonePose.MeDefault(), PhoneSelfie = PhonePose.SelfieDefault(), PhoneBack = PhonePose.BackDefault();   // how the phone's held in each mode ("Me": what pairs see too)
    public PhonePose PhoneRemote = PhonePose.RemoteDefault();   // how the phone's held while it's out for the toy remote (pairs see it so too)
    public PhonePose PhoneSeen = PhonePose.SeenDefault();   // how pairs see you hold it from a selfie (and "Me" after one) - your selfie screen stays as Selfie
    public System.Collections.Generic.Dictionary<string, SignPlace> SignPlaces = new();   // (each hand sign: where it's held - HandSigns.cs)
    // sound room (dev window, Sound FX): reverb and distance on the DPS impacts (or every sound)
    public bool IntroSeen;                      // the introduction (IntroWindow.cs) skipped or done: never shown again
    public Dictionary<string, float[]> SignEdits = new();   // hand signs' edits: "sign:side" - a move (arm lengths) and a turn, in the body's frame (SignEdit.cs)
    public bool PreserveEmotion, PreserveSign;
    public int IdleFace;                        // an idle face: a face style worn out of a DPS too (IdleFace.cs) - 0: none
    public float IdleFaceStrength = 0.8f;       // ...this strong (0.05 to 5)
    public bool IdleFaceLinked;   // (off: the upper face, mouth and cheeks each their own strength)
    public float IdleMouthStrength = 0.8f;
    public float IdleFaceTongueSide;         // (the idle face's tongue swung left (-) or right (+), degrees)
    public float IdleCheekStrength = 0.8f;   // (unlinked: the cheeks' own strength)
    public bool IdleFaceInEmotes;            // (the idle face worn over an animation's own expression too - off: it gives way while one plays)
    public bool IdleFaceCombine;             // (two expressions: the eyes from one, the mouth and cheeks from another)
    public int IdleFaceMouth;                // (combined: the mouth's expression - 0: none, the mouth left as it is)
    public List<IdleFacePreset>? IdleFaceFavorites = new();   // (saved idle faces, by name - IdleFace.cs)
    public bool IdleFaceTongue;  // ...the tongue out
    public bool IdleFaceDrool;   // ...drooling (off the lip: with the tongue in)
    public string? FacePoseFolder;             // (where Export Pose saved last)
    public float IdleFaceTongueLift;            // ...the tongue tipped up (+) or down (-), degrees
    public bool RoomEcho;                       // DPS impacts (yours, as the one entered): the room around them - pairs hear it so
    public bool SfxAll;
    public float SfxReverb = 0.08f;
    public float SfxRoom = 0.2f;
    public float SfxDamp = 0.6f;
    public float SfxWidth = 0.5f;
    public float SfxPreDelayMs = 12f;
    public float SfxFarReverb = 3f;
    public float SfxMuffle = 0.61f;
    public float SfxFarCutoff = 3500f;
    public float SfxPan = 0.7f;
    public MainSection[] SectionOrder = MainLayout.Default();
    public QuickBarSettings QuickBar = new();   // (the Quick Bar: what is on it, where and how - QuickBar.cs)
    public string SettingsPage = "General";
    public bool HideSettingsOverview = true;
    public HashSet<string> ClosedSettingsChapters = new();
    public HashSet<string> FavoriteSettings = new();
    public Dictionary<string, float> WindowZooms = new();   // per window: how much bigger it was made (ZoomWindow.cs)
    public float LastWindowZoom = 1f;           // the size last picked for any window: what windows not sized yet open at
    public float PairListRows;                  // 0 fits the list automatically until the first vertical resize
    public System.Numerics.Vector2? FightBarAt;                 // (the fight bar moved: its corner, as a share of the screen; null: bottom middle)
    public bool PhoneStick;                    // (the selfie stick out: the phone on its far end, the hand on its grip)
    public float PhoneStickLength = .55f;      // (...this long past arm's reach, metres - the wheel)
    public System.Numerics.Vector2? PhoneBarAt;                 // (the phone's bars moved: their corner, as a share of the screen; null: bottom middle)
    public Dictionary<string, System.Numerics.Vector2> PhoneCamRace = new() { ["Lalafell F"] = new(-0.011f, 0.167f), ["Lalafell M"] = new(-0.011f, 0.167f) };   // (the selfie camera per race / body: right (X), up (Y) - as drawn, times your size)
    public float PhoneCamHeight, PhoneSitDown, PhoneShake = 1f;   // (the back camera's shake as you walk: 0 none)
    public bool PhoneLight = true;                              // (the phone's light while its camera's up - only you see it)
    public float PhoneLightBrightness = 0.1f, PhoneLightRange = 3f, PhoneLightOut = 0f;   // (how bright, how far it reaches (x size), out from the lens toward the face (m, x size))
    public System.Numerics.Vector3 PhoneLightColour = new(1f, 0.95f, 0.88f);   // (its colour - a warm white)                           // (the phone camera brought down while sat - /sit, /groundsit)
    // (below: the phone's settings from before each mode had its own - read once, into the three above; the camera's,
    // the limits, the guides, the size and the case are still used from here)
    // (counted on your own game only - never sent, but for what you put in your Honorific title)
    public bool StatsOn = true;                 // (counting your stats - off: nothing counted)
    public int StatKills, StatDeaths;   // (DPS impacts - saved now and then, not on each one)
    public bool PhoneGrid = true;   // (the last two: from before there were more shapes - read once, into the one below)
    public string PhoneShape = "16:9";          // (the shot's shape - PhoneCaption.cs)
    public float PhoneTextAt = .62f, PhoneTextTall = 1f;   // (the text on the shot: how far down it, how tall its bar - times the text's own)
    public float PhoneCrowdWithin = 8f;        // (the people around, listed on the phone: this near you, metres)
    public bool PhoneCrowdNpc = true, PhoneCrowdPc = true;   // (...NPCs, players)
    public bool PhoneRightHand;                 // the phone in the right hand: every mode's setup mirrored
    public int PropKey;                         // held: props in the world react to the mouse, only then (0 = not set: always)
    public int PhoneAimKey = (int)VirtualKey.SHIFT;   // held in Selfie: the phone stays where it's held, the camera turns its view (down over your body); a tap: back on your face. 0 = not set
    // the phone camera's field of view - radians, as the game (and Cammy) have it: the game's own is 0.78, zooming in to
    // 0.69. As it comes out, and how far the wheel zooms in / out (a notch: the game's own step, 5 degrees)
    public float PhoneFovStart = .92f, PhoneFovLeast = .4f, PhoneFovMost = 1.35f;
    public System.Numerics.Vector3? PhoneCaseColor = new(1f, 0.74545455f, 0.9884299f);   // the selfie phone: its case's colour (sRGB)
    public float PhoneSize = 1f;
    public bool PhoneGuideSquare, PhoneGuideWide, PhoneHideHand = true;
    public float PhoneCamToward = -0.072f, PhoneCamUp, PhoneCamSide, PhoneSelfieLeft = 190f, PhoneSelfieRight = 170f, PhoneSelfieUp = 84f, PhoneSelfieDown = 82f, PhoneSelfieLowFar = 1f;
    public bool PhoneFlipCamera;   // (experimental: the selfie camera set by hand - rolls / flips with your body)   // (the selfie camera off the phone - the arm stays where it is)
    public System.Collections.Generic.Dictionary<string, Plugin.LeashSkinLook>? LeashSkinLooks;   // (dev) skins as tuned - else as they come
    public bool ServerInfoBar;                  // the server info bar (top right): pairs near you - an X while not connected / off
    public bool ShowStatuses = true;            // pairs' statuses over their names (CharacterStatus.cs) - yours is there either way
    public bool PovHead;                        // POV (General tab): your head shrunk and moved down in first person - only on your screen
    public float PovHeadSink = 15f;             // ...moved down this far (cm)
    public float PovHeadSize = 1f;              // ...shrunk to this (% of its size)
    public bool RpSounds = true;                // props: what they're heard doing (PropSounds.cs)
    public float SoundVolume = 0.75f;              // their loudness (on top of the game's sound effects volume)
    public float SoundDistance = 15f;              // how far from the camera they're still heard (m, 5-35) - full loudness within a tenth of it
    public bool SyncEnabled = true;
    public string SyncServer = string.Empty;    // empty: the default server
    public string DevKey = string.Empty;
    public bool AutoPair = true;
    public bool AutoPrefsHaveCodes;            // (each auto pair's choices kept with their sync code - CodeTrust.cs)
    public System.Collections.Generic.List<AutoPairPref> AutoPairPrefs = new();   // (per auto pair: paused, no hand holding / leash requests)                       // auto-pair with people another sync plugin syncs you with (AutoPair.cs)        // (the dev's tools: unlocked by the dev key - /slappy devkey)
    // the sync code is per character: these two are the character logged in now's (SyncOwner's) - the others' are kept
    // in CharacterSyncs, and swapped in when you log in with them (Sync.cs)
    public string SyncKey = string.Empty;       // our secret (the sync code is made from it); never shown
    public System.Collections.Generic.List<SyncPair> SyncPairs = new();
    public System.Collections.Generic.Dictionary<ulong, PairAudioSettings> PairAudio = new();
    public ulong SyncOwner;                     // the character (content id) SyncKey / SyncPairs are for - 0: the first one you log in with
    public System.Collections.Generic.Dictionary<string, CharacterSync> CharacterSyncs = new();
    // each character's sync code, as first seen (their hash -> code): another code claiming them later isn't taken
    // (in a file of their own: KnownCodes.cs. Read from here still, from before they were)
    public System.Collections.Generic.Dictionary<string, CodePin> CodePins = new();
    internal static bool CodesApart;
}
