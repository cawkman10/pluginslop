using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

/// <summary>What a frame of the windows begins with: the mouse, the screen, the keys.</summary>
internal sealed class FrameStart(Settings config, MouseOwner mouseOwner, Perf perf, Keys keys, Phone phone,
    SettingsWindow settingsWindow, OptionsWindow optionsWindow, IntroWindow introWindow, HiddenLooks hidden) {
    internal void Run() {
        if(mouseOwner is { Dragging: not null, ByHand: false }) mouseOwner.Buttons(ImGui.IsMouseDown(ImGuiMouseButton.Left), ImGui.IsMouseDown(ImGuiMouseButton.Right));
        perf.PerfFrame(false);
        var view = Dalamud.Bindings.ImGui.ImGui.GetMainViewport();
        Unseen.Screen(view.Pos, view.Size);
        hidden.Step();
        keys.FrameStart();
        // (every window with the keybinds in it closed while it waited for a key: not waiting any more - or no key of ours
        // works. The options window (/slappy settings) and the introduction show them too, without the main window up)
        // (nor with one set where there's no window: the phone bar's aim key)
        var setElsewhere = keys.Capturing == KeyList.PhoneAim.Number ? phone.IsOut && !GameGui.GameUiHidden : false;
        if(keys.Capturing != 0 && !setElsewhere && !settingsWindow.IsOpen && !optionsWindow.IsOpen && !introWindow.IsOpen) keys.Cancel();
        UseMoreArmExamples(config.MoreArmExamples);
    }
}
