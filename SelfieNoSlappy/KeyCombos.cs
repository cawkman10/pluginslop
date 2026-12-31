using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Dalamud.Game.ClientState.Keys;

namespace PhoneSelfie;

// The number follows a binding between windows, even when they give it different names.
internal static class KeyList {
    internal delegate ref int Shortcut(Settings settings);
    internal delegate ref bool Mode(Settings settings);
    internal enum Extra { None, Target, LeftHand, Wheel }
    internal sealed record Row(int Number, string Id, Shortcut Field, bool Clearable = true, Extra With = Extra.None, Mode? Toggle = null);

    internal static Row PhoneAim { get; } = new(18, nameof(Settings.PhoneAimKey), c => ref c.PhoneAimKey);
    private static readonly Row[] rows = [PhoneAim];

    internal static System.ReadOnlySpan<Row> All => rows;

    internal static Row For(int number) {
        foreach(var row in rows) if(row.Number == number) return row;
        return PhoneAim;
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
        GetWindowThreadProcessId(GetForegroundWindow(), out var process);
        return process == (uint)Environment.ProcessId;
    }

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

    internal static int ModsDown() =>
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
        var down = ModsDown();
        if((down & mods) != mods) return false;
        if(key == 0 ? mods == 0 : !ComboKeyDown(key, mods)) return false;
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

    private int[] combosSet = System.Array.Empty<int>();   // (every key you've set - Keys keeps it up to date)

    internal void NoteCombos() {
        var one = config.PhoneAimKey;
        if(one == 0) { if(combosSet.Length > 0) combosSet = []; }
        else if(combosSet.Length != 1 || combosSet[0] != one) combosSet = [one];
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

    internal void FrameStart() {
        UpdateTyping();   // (typing in the chat box: only the toys' stop key)
        NoteCombos();
    }

    /// <summary>Every frame (UI, first): whether you're typing somewhere.</summary>
    private unsafe void UpdateTyping() {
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
}

internal sealed partial class Keys {
    private int keysDrawnFrame;
    internal int CapturingSoFar { get; private set; }

    // (several windows can take a key in the same frame)
    internal bool UpdateKeyCapture(Settings target) {
        if(keysDrawnFrame == Dalamud.Bindings.ImGui.ImGui.GetFrameCount()) return false;
        keysDrawnFrame = Dalamud.Bindings.ImGui.ImGui.GetFrameCount();
        CaptureGuardTick();
        if(Capturing == 0) return false;

        var (done, cancelled, combo) = CaptureCombo();
        CapturingSoFar = combo;
        if(!done) return false;
        var which = Capturing;
        Capture(0);
        CapturingSoFar = 0;
        if(cancelled) return false;
        var binding = KeyList.For(which);
        binding.Field(target) = combo;
        return true;
    }
}
