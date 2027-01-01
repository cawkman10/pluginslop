using System;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using static GrabbySlappy.PluginInfo;
using Verb = GrabbySlappy.CommandTable.Verb;

namespace GrabbySlappy;

/// <summary>What's typed after /slappy, and whom it goes to.</summary>
internal sealed class SlashCommands(SlashCommands.Windows windows, NamedCommands namedCommands, SwitchCommands switchCommands, InteractionStop interactionStop,
    CharacterStatus characterStatus, QuickBar quickBar, Phone phone, PhoneSnap phoneSnap, Signs signs, Fight fight, Tumbling tumbling, Throwing throwing, Tipsiness tipsiness, GameHub games, Carrying carrying, HeldHands heldHands, Minions minions) {
    /// <summary>The windows they open.</summary>
    internal sealed record Windows(SettingsWindow Main, Window Options, Window Intro, Window Dangle, Window Faces, Window Signs, Window Props, Window Games, QuickBarWindow QuickBar);

    // (the full plugin's names: only one of the two runs at a time - Entry.cs)
    private static readonly string[] CommandNames = { "/slappy", "/grabby", "/slappygrabby", "/slappyandgrabby", "/slappy&grabby" };

    internal void Listen() {
        foreach(var name in CommandNames)
            if(Commands.AddHandler(name, new CommandInfo((_, args) => OnCommand(args)) {
                HelpMessage = $"Open {PluginName}. /slappy games, phone, dangle, faces, signs, props or status: open one of its windows. /slappy stop: end everything. /slappy on | off: turn it on or off. /slappy help: all commands.",
                ShowInHelp = name == CommandNames[0],
            })) ours.Add(name);
    }

    // (another plugin's by one of these names isn't ours to take away)
    private static readonly System.Collections.Generic.List<string> ours = new();
    internal static void Unlisten() { foreach(var name in ours) Commands.RemoveHandler(name); ours.Clear(); }

    private void OnCommand(string args) {
        var arg = args.Trim();
        Log.Act("command", $"/slappy {new OurText(CommandWords.Known(arg))}");
        foreach(var (call, rest) in CommandTable.Matches(arg)) {
            switch(call) {
                case Verb.Caffeine: if(tipsiness.Command(rest) is { } feels) Chat.Print($"[{PluginName}] {feels}"); return;
                case Verb.Debug: switchCommands.Debug(); return;
                case Verb.Mark: SwitchCommands.Mark(); return;
                case Verb.Enable: switchCommands.Enabled(arg); return;
                case Verb.Stop: interactionStop.Command(arg); return;
                case Verb.Dangle: windows.Dangle.Toggle(); return;
                case Verb.Faces: windows.Faces.Toggle(); return;
                case Verb.Signs: windows.Signs.Toggle(); return;
                case Verb.Status: characterStatus.Window.Toggle(); return;
                case Verb.StatusName: characterStatus.ByName(rest); return;
                case Verb.Props: windows.Props.Toggle(); return;
                case Verb.Games: windows.Games.Toggle(); return;
                case Verb.Bar: quickBar.Toggle(); return;
                case Verb.BarSettings: windows.QuickBar.OpenFor(-1); return;
                case Verb.Photo: if(phone.IsOut) phoneSnap.Take(); else Say($"[{PluginName}] Take out the phone first with /slappy phone."); return;
                case Verb.SignsOff: signs.LowerSign(); return;
                case Verb.Face: namedCommands.Face(rest); return;
                case Verb.Sign: namedCommands.Sign(rest); return;
                case Verb.Emote: namedCommands.Sign(rest); return;
                case Verb.Fight: fight.FightCommand(rest); return;
                case Verb.Drop: tumbling.RpDropAll(); return;
                case Verb.Throw: throwing.RpThrowNow(rest); return;
                case Verb.Phone: phone.Toggle(); return;
                case Verb.Carry: carrying.Toggle(); return;
                case Verb.Carries: carrying.ToggleWindow(); return;
                case Verb.HoldHands: heldHands.Toggle(); return;
                case Verb.Minion: minions.Command(rest); return;
                case Verb.ChangePose: if(!carrying.NextWay() && !games.Around.SitsOtherwise()) Say($"[{PluginName}] /slappy cpose changes the way you carry someone, or sit at a game or on your furniture."); return;
                case Verb.Settings: windows.Options.IsOpen = true; return;
                case Verb.Intro: windows.Intro.IsOpen = true; return;
                case Verb.Window: windows.Main.Toggle(); return;
            }
        }
        Chat.Print($"[{PluginName}] /slappy: main window. games, phone, photo, dangle, faces, face <name>, signs, sign <name>, signs off, props, throw, drop, status, status <name>, fight, carry, hold hands, cpose, caffeine. bar, bar settings: the Quick Bar. settings, intro. stop: end everything. on, off.");
    }
}
