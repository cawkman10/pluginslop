using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Dalamud.Game.ClientState.Keys;

namespace GrabbySlappy;

// The number follows a binding between windows, even when they give it different names.
internal static class KeyList {
    internal delegate ref int Shortcut(Settings settings);
    internal delegate ref bool Mode(Settings settings);
    internal enum Extra { None, Grab, Target, LeftHand, Wheel }
    internal sealed record Row(int Number, string Id, Shortcut Field, bool Clearable = true, Extra With = Extra.None, Mode? Toggle = null);

    internal static Row Grab { get; } = new(1, nameof(Settings.Key), c => ref c.Key);
    internal static Row LetGo { get; } = new(6, nameof(Settings.LetGoKey), c => ref c.LetGoKey);
    internal static Row Crouch { get; } = new(9, nameof(Settings.CrouchKey), c => ref c.CrouchKey, With: Extra.Wheel);
    internal static Row LeftHand { get; } = new(10, nameof(Settings.LeftHandKey), c => ref c.LeftHandKey, false);
    internal static Row RightHand { get; } = new(11, nameof(Settings.RightHandKey), c => ref c.RightHandKey, false);
    internal static Row PhoneAim { get; } = new(18, nameof(Settings.PhoneAimKey), c => ref c.PhoneAimKey);

    internal static Row HandLock { get; } = new(3, nameof(Settings.HandLockKey), c => ref c.HandLockKey);

    private static readonly Row[] rows = [
        Grab, LeftHand, RightHand, HandLock, LetGo, Crouch, PhoneAim,
    ];

    internal static System.ReadOnlySpan<Row> All => rows;

    internal static Row For(int number) {
        foreach(var row in rows) if(row.Number == number) return row;
        return Grab;
    }
}

// Key settings can be combos: Alt + Shift + L, or just Alt + Shift. Stored in the same int as before - the low byte
// is the key (0: modifiers only), these bits the modifiers that go with it. An old single key (Alt, L...) still reads
// the same.
/// <summary>Reads keybind combos, tracks fresh key presses, captures new bindings, and enforces job and HUD conditions.</summary>
internal sealed partial class Keys {
    private readonly Settings config;

    internal Keys(Settings config) => this.config = config;

    [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint process);

    // (a mouse button: straight from the mouse - the game's key state doesn't have them all; only with the game in front)
    internal static bool MouseKey(VirtualKey key) => key is VirtualKey.LBUTTON or VirtualKey.RBUTTON or VirtualKey.MBUTTON or VirtualKey.XBUTTON1 or VirtualKey.XBUTTON2;
    internal static bool MouseKeyDown(VirtualKey key) => (GetAsyncKeyState((int)key) & 0x8000) != 0 && GameInFront();
    internal static bool KeyDown(VirtualKey key) => MouseKey(key) ? MouseKeyDown(key) : Services.Keys.IsVirtualKeyValid(key) && Services.Keys[key];

    /// <summary>The game's window is the one in front (a click elsewhere isn't on the game).</summary>
    internal static bool GameInFront() {
        // (asked many times a frame: Windows once a phase of it)
        var phase = Presence.AsOf;
        if(inFront is var known && known >> 1 == phase) return (known & 1) != 0;
        GetWindowThreadProcessId(GetForegroundWindow(), out var process);
        var front = process == (uint)Environment.ProcessId;
        inFront = (long)phase << 1 | (front ? 1L : 0);
        return front;
    }
    private static long inFront = long.MinValue;   // (the phase it was asked in, and what the answer was: together, any thread may ask)

    private const int ComboCtrl = 0x100, ComboShift = 0x200, ComboAlt = 0x400, ComboMods = ComboCtrl | ComboShift | ComboAlt;

    internal static int ModFlag(VirtualKey key) => key switch {
        VirtualKey.CONTROL or VirtualKey.LCONTROL or VirtualKey.RCONTROL => ComboCtrl,
        VirtualKey.SHIFT or VirtualKey.LSHIFT or VirtualKey.RSHIFT => ComboShift,
        VirtualKey.MENU or VirtualKey.LMENU or VirtualKey.RMENU => ComboAlt,
        _ => 0,
    };

    /// <summary>The modifiers a combo needs, and its key (0: none) - an old single modifier key counted as a modifier.</summary>
    internal static (int Mods, VirtualKey Key) SplitCombo(int combo) {
        var key = (VirtualKey)(combo & 0xFF);
        var mods = combo & ComboMods;
        if(ModFlag(key) is var flag and not 0) { mods |= flag; key = 0; }
        return (mods, key);
    }

    internal static int ModsDown() {
        var phase = Presence.AsOf;
        if(!Moment.Keeps) return ModsNow();
        if(modsAt != phase) (modsAt, mods) = (phase, ModsNow());
        return mods;
    }
    private static int modsAt = int.MinValue, mods;   // (the phase's: the frame's own thread)
    internal static int ModsNow() =>
        (KeyDown(VirtualKey.CONTROL) ? ComboCtrl : 0) | (KeyDown(VirtualKey.SHIFT) ? ComboShift : 0) | (KeyDown(VirtualKey.MENU) ? ComboAlt : 0);

    private bool keysOff;   // (the wrong job, the wrong HUD layout, the weapon out - KeyConditions.cs)

    /// <summary>(The phone in Selfie) its aim key: every other key of ours on the same modifier / key off till it's put
    /// away - Shift for the aim, Shift for a kiss: only the aim. 0: none.</summary>
    private int phoneAimClaim;
    internal void Claim(int combo) => phoneAimClaim = combo;

    internal bool Down(int combo) => !typingNow && !keysOff && Held(combo);
    private bool Held(int combo) => ComboHeld(combo, phoneAimClaim);

    private bool ComboHeld(int combo, int aim) {
        if(combo == 0) return false;
        var (mods, key) = SplitCombo(combo);
        if(aim != 0 && combo != aim) {
            var (aimMods, aimKey) = SplitCombo(aim);
            if((mods & aimMods) != 0 || (aimKey != 0 && key == aimKey)) return false;
        }
        if(key == 0 ? mods == 0 : !ComboKeyDown(key, mods)) return false;   // (first: nearly always up)
        var down = ModsDown();
        if((down & mods) != mods) return false;
        // (another of your keys that's this one and more - Ctrl + 1 against 1, Alt + X against Alt - held whole: that one,
        // not this)
        foreach(var other in combosSet) {
            if(other == combo) continue;
            var (otherMods, otherKey) = SplitCombo(other);
            if((otherMods & mods) != mods || (key != 0 && otherKey != key)) continue;
            if(otherMods == mods && (key != 0 || otherKey == 0)) continue;   // (not more than this one)
            if((down & otherMods) == otherMods && (otherKey == 0 || ComboKeyDown(otherKey, otherMods))) return false;
        }
        return true;
    }

    /// <summary>A combo's key down: one with modifiers (or any, with Override game keybinds) read from Windows - the game's own
    /// state of it is cleared (ComboKeysTick).</summary>
    private bool ComboKeyDown(VirtualKey key, int mods) =>
        (mods != 0 || overridingGameKeybinds) && !MouseKey(key) ? (GetAsyncKeyState((int)key) & 0x8000) != 0 && GameInFront() : KeyDown(key);

    private bool overridingGameKeybinds;

    /// <summary>Every game tick, before the game reads its keys: a combo with modifiers held whole - its key kept from the
    /// game (Alt + Numpad 1 doesn't do what Numpad 1 does too). With Override game keybinds, single keys too. Not while you're
    /// typing or setting a key.</summary>
    internal void ComboKeysTick() {
        overridingGameKeybinds = config.OverrideGameKeybinds && config.Enabled && Moment.LoggedIn;
        if(keysOff || Capturing != 0 || !config.Enabled) return;
        var down = ModsDown();
        if(down == 0 && !overridingGameKeybinds) return;
        UpdateTyping();   // (just begun: these keys are the text's)
        if(typingNow) return;
        try {
            foreach(var combo in combosSet) {
                var (mods, key) = SplitCombo(combo);
                if(key == 0 || MouseKey(key)) continue;
                if(mods == 0 ? !overridingGameKeybinds : (down & mods) != mods) continue;
                if(Services.Keys.IsVirtualKeyValid(key) && Services.Keys[key]) Services.Keys[key] = false;
            }
        } catch(System.Exception ex) {
            Log.Warning($"[keys] combo keys: {ex}");
        }
    }

    /// <summary>The key of one you've set is down (with no modifiers of its own looked at): no frame's to be left out.</summary>
    internal bool AnyDown() {
        if(keysOff) return false;
        foreach(var combo in combosSet) if(SplitCombo(combo) is var (mods, key) && key != 0 && ComboKeyDown(key, mods)) return true;
        return false;
    }

    private int[] combosSet = System.Array.Empty<int>();   // (every key you've set - Keys keeps it up to date)

    internal bool Binds(VirtualKey key) {
        foreach(var combo in combosSet) if(SplitCombo(combo).Key == key) return true;
        return false;
    }

    internal void NoteCombos() {
        // (every frame, and nearly always the same as the last)
        Span<int> set = stackalloc int[KeyList.All.Length];
        var many = 0;
        foreach(var row in KeyList.All) {
            var one = row.Field(config);
            if(one != 0 && !set[..many].Contains(one)) set[many++] = one;
        }
        if(!set[..many].SequenceEqual(combosSet)) combosSet = set[..many].ToArray();
    }

    internal static string ComboLabel(int combo) {
        if(combo == 0) return "Not set";
        var (mods, key) = SplitCombo(combo);
        var parts = new List<string>();
        if((mods & ComboCtrl) != 0) parts.Add("Ctrl");
        if((mods & ComboShift) != 0) parts.Add("Shift");
        if((mods & ComboAlt) != 0) parts.Add("Alt");
        if(key != 0) parts.Add(KeyLabel(key));
        return string.Join(" + ", parts);
    }

    // ---- typing: the game's chat box (or any text field of its), or one of ours / another plugin's
    private bool typingNow;
    internal bool Typing => typingNow;

    private uint looked;
    internal void FrameStart() {
        // (your job, the HUD's layout, which keys you've set: a few times a second's soon enough)
        if(looked++ % 8 != 0 && Capturing == 0) return;
        keysOff = !KeysAllowedNow();
        NoteCombos();
    }

    /// <summary>Every frame (UI, first): whether you're typing somewhere.</summary>
    internal unsafe void UpdateTyping() {
        var typing = false;
        try {
            if(Dalamud.Bindings.ImGui.ImGui.GetIO().WantTextInput) typing = true;
            var atk = FFXIVClientStructs.FFXIV.Client.UI.RaptureAtkModule.Instance();
            if(!typing && atk != null && atk->AtkModule.IsTextInputActive()) typing = true;
        } catch(System.Exception) { }
        typingNow = typing;
    }

    // ---- setting one: hold the keys - a key with the modifiers held sets it at once; only modifiers: set when let go
    internal int Capturing { get; private set; }
    internal void Capture(int which) => Capturing = which;
    private int captureMods;

    /// <summary>While a key setting is being set: the combo so far ("Alt + Shift + ..."), or the one chosen (Done).</summary>
    private int captureFor;          // (which setting's being set - a new one: the mouse has to be let go of first)
    private bool captureArmed;
    internal int CaptureMouseGuard { get; private set; }  // (a mouse button was just set: its letting go isn't a click on the setting's button again)
    private static readonly VirtualKey[] MouseKeys = { VirtualKey.LBUTTON, VirtualKey.RBUTTON, VirtualKey.MBUTTON, VirtualKey.XBUTTON1, VirtualKey.XBUTTON2 };

    /// <summary>No longer waiting for a key (its windows closed): what it had so far forgotten too, or the next one starts with it.</summary>
    internal void Cancel() {
        Capturing = 0;
        captureMods = 0; captureFor = 0; captureArmed = false;
    }

    internal void CaptureGuardTick() {
        if(CaptureMouseGuard <= 0) return;
        foreach(var button in MouseKeys) if(MouseKeyDown(button)) { CaptureMouseGuard = 3; return; }
        CaptureMouseGuard--;
    }

    internal (bool Done, bool Cancelled, int Combo) CaptureCombo() {
        if(KeyDown(VirtualKey.ESCAPE)) { captureMods = 0; captureFor = 0; return (true, true, 0); }
        var mods = ModsDown();
        // a mouse button: any of them - once the click that started this has been let go of
        if(Capturing != captureFor) { captureFor = Capturing; captureArmed = false; }
        var pressed = (VirtualKey)0;
        foreach(var button in MouseKeys) if(MouseKeyDown(button)) { pressed = button; break; }
        if(!captureArmed) { if(pressed == 0) captureArmed = true; }
        else if(pressed != 0) {
            captureMods = 0; captureFor = 0; CaptureMouseGuard = 3;
            return (true, false, (int)pressed | mods);
        }
        foreach(var key in Services.Keys.GetValidVirtualKeys()) {
            if(MouseKey(key) || key == VirtualKey.ESCAPE || ModFlag(key) != 0 || !Services.Keys[key]) continue;
            var chosen = (int)key | mods;
            captureMods = 0; captureFor = 0;
            return (true, false, chosen);
        }
        captureMods |= mods;
        if(mods == 0 && captureMods != 0) {
            var chosen = captureMods;
            captureMods = 0; captureFor = 0;
            return (true, false, chosen);
        }
        return (false, false, captureMods);
    }

    // Two commands can have the same combo. Each gets the press.
    private readonly bool[] wasDown = new bool[KeyList.All.Length];

    /// <summary>Pressed just now: once for each press. Asked every frame, by one: held since you were typing, setting a key or had the keys off, it
    /// isn't a new press.</summary>
    internal bool Pressed(KeyList.Row binding) {
        ref var was = ref wasDown[binding.Number - 1];
        var down = Held(binding.Field(config));
        var pressed = down && !was && Capturing == 0 && !typingNow && !keysOff;
        was = down || Capturing != 0;   // (the key being set is held as it's set: used up, till it's let go of)
        return pressed;
    }
}
