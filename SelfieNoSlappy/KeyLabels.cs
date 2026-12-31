using System;
using System.Runtime.InteropServices;
using Dalamud.Game.ClientState.Keys;

namespace PhoneSelfie;

internal sealed partial class Keys {
    [DllImport("user32.dll")] private static extern uint MapVirtualKeyW(uint code, uint how);

    internal static string KeyLabel(VirtualKey key) {
        switch(key) {
            case 0: return "not set";
            case VirtualKey.MENU: return "Alt";
            case VirtualKey.CONTROL: return "Ctrl";
            case VirtualKey.SHIFT: return "Shift";
            case VirtualKey.SPACE: return "Space";
            case VirtualKey.RETURN: return "Enter";
            case VirtualKey.BACK: return "Backspace";
            case VirtualKey.TAB: return "Tab";
            case VirtualKey.ESCAPE: return "Esc";
            case VirtualKey.CAPITAL: return "Caps Lock";
            case VirtualKey.PRIOR: return "Page Up";
            case VirtualKey.NEXT: return "Page Down";
            case VirtualKey.END: return "End";
            case VirtualKey.HOME: return "Home";
            case VirtualKey.INSERT: return "Insert";
            case VirtualKey.DELETE: return "Delete";
            case VirtualKey.LEFT: return "Left";
            case VirtualKey.RIGHT: return "Right";
            case VirtualKey.UP: return "Up";
            case VirtualKey.DOWN: return "Down";
            case VirtualKey.XBUTTON1: return "Mouse 4";
            case VirtualKey.XBUTTON2: return "Mouse 5";
            case VirtualKey.MBUTTON: return "Middle Click";
            case VirtualKey.LBUTTON: return "Left Click";
            case VirtualKey.RBUTTON: return "Right Click";
            case VirtualKey.MULTIPLY: return "Numpad *";
            case VirtualKey.ADD: return "Numpad +";
            case VirtualKey.SUBTRACT: return "Numpad -";
            case VirtualKey.DECIMAL: return "Numpad .";
            case VirtualKey.DIVIDE: return "Numpad /";
        }
        var name = key.ToString();
        if(name.StartsWith("KEY_", StringComparison.Ordinal)) return name[4..];
        if(name.StartsWith("NUMPAD", StringComparison.Ordinal)) return "Numpad " + name[6..];
        // the punctuation keys (OEM_PERIOD, OEM_7...): the character on that key, as your keyboard layout has it
        if(name.StartsWith("OEM_", StringComparison.Ordinal)) {
            try {
                var character = MapVirtualKeyW((uint)key, 2) & 0x7FFFFFFF;   // (2: the key's unshifted character)
                if(character is > 32 and < 0xFFFF) return ((char)character).ToString().ToUpperInvariant();
            } catch { }
        }
        return name;
    }
}
