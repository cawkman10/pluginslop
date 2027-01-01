using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using static GrabbySlappy.PluginInfo;

namespace GrabbySlappy;

/// <summary>The first time the main window opens: what there is and how to get to it, on one page.</summary>
internal sealed class IntroWindow : Window {
    private readonly Settings config;
    private readonly Action save;

    public IntroWindow(Settings config, Action save) : base($"Welcome to {PluginName}###GrabbySlappyIntro", ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.AlwaysAutoResize) {
        this.config = config;
        this.save = save;
    }

    public override void OnClose() {
        if(config.IntroSeen) return;
        config.IntroSeen = true;
        save();
    }

    private static readonly (string Command, string What)[] List = {
        ("/proper", "The main window"),
        ("/proper games", "Races, pool, cards, chess, darts and the fight"),
        ("/proper phone", "Take out a phone, or put it away"),
        ("/proper dangle", "Let your limbs hang loose"),
        ("/proper hold hands", "Take the hand of the pair you target. They're asked first"),
        ("/proper carry", "Pick up the pair you target. They're asked first"),
        ("/proper faces", "Wear an expression"),
        ("/proper signs", "Hand signs and pair emotes"),
        ("/proper props", "Drinks, smokes, books and more"),
        ("/proper status", "A few words over your name"),
        ("/proper stop", "End everything"),
    };

    public override void Draw() {
        var em = ImGui.GetFontSize();
        var width = 30 * em;
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
        ImGui.TextUnformatted("Things to do with your character while you hang out: games, a phone, props, faces and signs.");
        ImGui.Spacing();
        ImGui.TextUnformatted($"Hold {ComboLabel(config.Key)} and click somebody to slap them, or keep the button down to leave your hand there. Over the bust and the hips it only hovers, whoever does it.");
        ImGui.Spacing();
        ImGui.TextColored(Look.Muted, $"Your pairs see them on you, and you see theirs. That works with everyone who has {OriginalName} too. Its leashes and 18+ features aren't in this version, and requests for them are declined for you.");
        ImGui.PopTextWrapPos();
        ImGui.Dummy(new Vector2(0, 0.4f * em));
        Look.Label("Commands");
        if(ImGui.BeginTable("##introcommands", 2, ImGuiTableFlags.SizingFixedFit)) {
            foreach(var (command, what) in List) {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(command);
                ImGui.TableNextColumn();
                ImGui.TextColored(Look.Muted, "  " + what);
            }
            ImGui.EndTable();
        }
        ImGui.Dummy(new Vector2(0, 0.4f * em));
        if(Look.TextTile("introdone", "Got it", 8 * em, 1.9f * em, true, Look.Accent)) IsOpen = false;
    }
}
