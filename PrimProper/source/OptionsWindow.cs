using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using static GrabbySlappy.Look;

namespace GrabbySlappy;

/// <summary>Draws audio toggles, volume sliders, and hearing distance controls in the settings window.</summary>
internal static class SoundOptions {
    internal static bool Sound(Settings config) {
        var changed = false;
        ImGui.Spacing();
        changed |= UiToggle("RP props##snd", ref config.RpSounds);
        if(ImGui.IsItemHovered()) PluginTip.Text("Lighters, bottles opened, drinks poured, bites, balls and darts.");
        ImGui.Spacing();
        ImGui.SetNextItemWidth(220 * Scale);
        var percent = (int)MathF.Round(config.SoundVolume * 100);
        if(ImGui.SliderInt("Volume##snd", ref percent, 0, 200, "%d%%")) { config.SoundVolume = percent / 100f; changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Text("Relative to the game's sound effects volume.");
        ImGui.SetNextItemWidth(220 * Scale);
        var meters = (int)MathF.Round(config.SoundDistance);
        if(ImGui.SliderInt("Hearing distance##snd", ref meters, 5, 35, "%d m")) { config.SoundDistance = meters; changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Text("Maximum distance from your camera where sounds can be heard. Sounds fade out with distance.");
        ImGui.TextDisabled("Automatically muted when the game mutes background audio (System Configuration > Sound).");
        return changed;
    }
}

// The options window (the cog in the main window's title bar).
internal sealed partial class OptionsWindow : Window {
    private readonly Settings mainConfig;
    private readonly Keys keys;
    private readonly KeyConditions keyConditions;
    private readonly GhostPicture ghosts;
    private readonly PluginLinks pluginLinks;
    private readonly Lazy<SettingsConnection> connection;
    private readonly TakeOver takeOver;
    private readonly Action save;
    private readonly Action<Settings> updateKeyCapture;
    private readonly Action<int, int, float> bindingButton;

    internal OptionsWindow(Settings mainConfig, Keys keys, KeyConditions keyConditions, GhostPicture ghosts,
        PluginLinks pluginLinks, Lazy<SettingsConnection> connection, TakeOver takeOver, Action save, Action<Settings> updateKeyCapture, Action<int, int, float> bindingButton)
        : base($"{PluginInfo.PluginName} settings###GrabbySlappyOptions") {
        this.mainConfig = mainConfig;
        this.keys = keys;
        this.keyConditions = keyConditions;
        this.ghosts = ghosts;
        this.pluginLinks = pluginLinks;
        this.connection = connection;
        this.takeOver = takeOver;
        this.save = save;
        this.updateKeyCapture = updateKeyCapture;
        this.bindingButton = bindingButton;
        Size = new Vector2(900, 580);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(360, 240), MaximumSize = new Vector2(4000, 4000) };
        Flags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
    }

    private static float Scale => UiScale;
    public override void OnOpen() {
        told = SupportSettings.Of(mainConfig);
        search = indexed = string.Empty;
        resetPage = null;
        taking = false;
        original = takeOver.There;
        tookSays = string.Empty;
        drawer = modified = false;
        pendingReset = null;
        scrollTop = true;
    }

    public void ShowKeys() { IsOpen = true; Navigate(Page.Keybinds); }

    // ---------------------------------------------------------------- consent

    private static readonly string[] ConsentModes = { "Dalamud Toast", "Centered Window" };
    private static readonly string[] ConsentSounds = { "None", "Sound 1", "Sound 2", "Sound 3", "Sound 4", "Sound 5", "Sound 6", "Sound 7", "Sound 8",
                                                       "Sound 9", "Sound 10", "Sound 11", "Sound 12", "Sound 13", "Sound 14", "Sound 15", "Sound 16" };
}
