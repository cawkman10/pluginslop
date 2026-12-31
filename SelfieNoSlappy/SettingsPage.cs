using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace PhoneSelfie;

/// <summary>The settings window: what isn't on the phone's own bar.</summary>
internal sealed class SettingsPage(Settings config, Keys keys, Phone phone, HeldLooks looks, Action togglePhone, Action save) {
    private bool open;
    internal bool Open => open;
    internal void Toggle() => open = !open;

    internal void Draw() {
        if(!open) return;
        ImGui.SetNextWindowSize(new Vector2(28, 30) * ImGui.GetFontSize(), ImGuiCond.FirstUseEver);
        if(ImGui.Begin("Selfie NoSlappy###PhoneSelfieSettings", ref open)) Body();
        ImGui.End();
    }

    private void Body() {
        if(ImGui.Button(phone.IsOut ? "Put the phone away" : "Take the phone out")) togglePhone();
        ImGui.SameLine();
        ImGui.TextDisabled("/selfie");
        ImGui.Spacing();
        Heading("Keys");
        ImGui.TextUnformatted("Aim key (held in Selfie: look around without moving the phone)");
        if(keys.Capturing == KeyList.PhoneAim.Number) {
            ImGui.Button("Press a key... (Esc: cancel)");
            if(keys.UpdateKeyCapture(config)) save();
        } else {
            if(ImGui.Button(Keys.ComboLabel(config.PhoneAimKey) + "##aim") && keys.CaptureMouseGuard <= 0) keys.Capture(KeyList.PhoneAim.Number);
            keys.UpdateKeyCapture(config);
            ImGui.SameLine();
            if(ImGui.SmallButton("Clear")) { config.PhoneAimKey = 0; save(); }
        }
        ImGui.TextDisabled("Hold Space for a second to take a picture. A tap still jumps.");
        ImGui.TextDisabled("Right-click in Selfie: the phone in your other hand.");
        Heading("Pictures");
        Check("Shutter sound", ref config.ShutterSound);
        if(config.ShutterSound) Slide("Volume", ref config.ShutterVolume, 0, 1, "%.2f");
        ImGui.TextDisabled("Saved to Pictures\\PhoneSelfie, and copied to the clipboard.");
        Heading("Phone");
        Check("Phone in the right hand", ref config.PhoneRightHand);
        Slide("Camera shake while walking", ref config.PhoneShake, 0, 2, "%.2f");
        Check("Light on your face (only you see it)", ref config.PhoneLight);
        if(config.PhoneLight) {
            Slide("Brightness", ref config.PhoneLightBrightness, 0, 1, "%.2f");
            Slide("Reach", ref config.PhoneLightRange, .5f, 8, "%.1f");
            if(ImGui.ColorEdit3("Colour", ref config.PhoneLightColour, ImGuiColorEditFlags.NoInputs)) { }
            if(ImGui.IsItemDeactivatedAfterEdit()) save();
        }
        Heading("Game");
        Check("Use standard movement while the phone's out", ref config.StandardWhilePhone);
        ImGui.TextDisabled("Only matters with legacy movement on. Yours is put back after.");
        Check("Undo Customize+ on the phone's arm", ref config.CancelArmChanges);
        Heading("Help");
        if(phone.IsOut && !looks.Works) ImGui.TextWrapped("Penumbra isn't giving out the phone's model (yet): in \"Me\" mode the phone and stick aren't drawn. Selfie and Back work without it.");
        if(ImGui.Checkbox("Debug log", ref config.DebugLog)) { LoggingOn = config.DebugLog; save(); }
        ImGui.TextWrapped("Only the phone from Slappy & Grabby by CandyApple, AdysonLN and link-0402 (GPL-3.0), changed. No server, no pairing. Please don't ask them for help with this version.");
    }

    private static void Heading(string name) {
        ImGui.Spacing();
        ImGui.TextUnformatted(name);
        ImGui.Separator();
    }

    private void Check(string name, ref bool on) { if(ImGui.Checkbox(name, ref on)) save(); }

    private void Slide(string name, ref float value, float least, float most, string format) {
        ImGui.SetNextItemWidth(12 * ImGui.GetFontSize());
        ImGui.SliderFloat(name, ref value, least, most, format);
        if(ImGui.IsItemDeactivatedAfterEdit()) save();
    }
}
