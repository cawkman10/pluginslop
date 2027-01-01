using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using static GrabbySlappy.Look;
using static GrabbySlappy.PluginInfo;
using Extra = GrabbySlappy.KeyList.Extra;
using Verb = GrabbySlappy.CommandTable.Verb;

namespace GrabbySlappy;

/// <summary>Defines the action tiles in the Fun and Character groups shared by the main window and Quick Bar.</summary>
internal sealed class MainTiles {
    /// <summary>Bar: on the Quick Bar only.</summary>
    internal enum Group { Fun, Character, Bar }

    internal sealed record Tile(Group Row, string Id, FontAwesomeIcon Icon, string Label, Verb Verb, KeyList.Row? Key,
        Func<bool> IsOn, Action Do, string Tip, string KeyTip = "", bool OnTarget = false,
        Func<bool, (bool Waiting, bool NeedsTarget)>? State = null) {
        internal string Command => CommandTable.Text(Verb);
        internal int Combo(Settings config) => Key?.Field(config) ?? 0;
        /// <summary>Something else it does while it's on, for the Quick Bar (Shift and a right click). OtherName: what that is now - null: nothing.</summary>
        internal Action? Other { get; init; }
        internal Func<string?>? OtherName { get; init; }
        /// <summary>What's on now, in a word or two: said beside the tile's name in the main window.</summary>
        internal Func<string?>? Says { get; init; }
        internal bool Lit { get; private set; }
        internal void Refresh() => Lit = IsOn();

        // (waiting and the target are live, even between the Quick Bar's looks)
        internal (bool Waiting, bool Missing) Now() {
            if(State == null) return default;
            var (waiting, needsTarget) = State(Lit);
            return (waiting, needsTarget && Targets.Target == null);
        }
    }

    private readonly Tile[] tiles;
    internal IReadOnlyList<Tile> Fun { get; }
    /// <summary>...with what's only on the Quick Bar.</summary>
    internal IReadOnlyList<Tile> OnBar { get; }
    internal IReadOnlyList<Tile> Character { get; }

    internal MainTiles(Settings config, Fight fight, Phone phone, PhoneSnap phoneSnap, Window dangleWindow, Window idleFaceWindow, SignSelection signSelection,
        Window signsWindow, Props props, Window rpWindow, CharacterStatus characterStatus, GameHub games, Carrying carrying, HeldHands heldHands, Minions minions) {
        tiles = [
            new(Group.Fun, "games", FontAwesomeIcon.Gamepad, "Games", Verb.Games, null,
                () => games.GamesAny, games.Window.Toggle,
                "Kart races, pool, poker, blackjack, roulette, chess, checkers, darts, balls and the fight. (/slappy games)") { Says = static () => "playing" },
            // (in the Games window: a button of its own only on the Quick Bar)
            new(Group.Bar, "fight", FontAwesomeIcon.FistRaised, "Fight", Verb.Fight, null,
                () => fight.On, () => fight.FightCommand(string.Empty),
                "Start a fight with your target, or open the fight menu. (/slappy fight)", OnTarget: true),
            new(Group.Fun, "hands", FontAwesomeIcon.HandHoldingHeart, "Hold hands", Verb.HoldHands, null,
                () => heldHands.Asks.Count > 0 || heldHands.With.Count > 0, heldHands.Toggle,
                "Take your target's hand and walk together. They're asked first. Click again to let go. (/slappy hold hands)", OnTarget: true,
                State: on => (heldHands.Waiting, !on)) { Says = heldHands.Who },
            new(Group.Fun, "carry", FontAwesomeIcon.PeopleCarry, "Carry", Verb.Carry, null,
                () => carrying.Ones.Count > 0 || carrying.CarriedBy != 0, () => carrying.Toggle(),
                "Pick up your target. They're asked first. Click again on them to put them down, or to get down yourself. (/slappy carry)", OnTarget: true,
                State: on => (carrying.Waiting, !on)) { Says = carrying.Who },
            new(Group.Fun, "minion", FontAwesomeIcon.Paw, "Minion", Verb.Minion, null,
                () => minions.Holding, minions.Toggle,
                "Pick up your minion, in your arms or on your head. Click again to put it down. (/slappy minion, then arms, head, throw or down)") {
                Other = minions.Aim, OtherName = () => minions.Holding ? "Throw" : null, Says = minions.Who },
            new(Group.Fun, "phone", FontAwesomeIcon.MobileAlt, "Phone", Verb.Phone, null,
                () => phone.IsOut, phone.Toggle,
                "Hold a phone for selfies, back-camera shots, or watching yourself hold it. (/slappy phone)") {
                Other = phoneSnap.Take, OtherName = () => phone.IsOut && !phoneSnap.Taking ? "Take photo" : null, Says = static () => "in hand" },
            new(Group.Fun, "dangle", FontAwesomeIcon.Feather, "Dangle", Verb.Dangle, null,
                () => (config.DangleParts & LooseAll) != 0, dangleWindow.Toggle,
                "Choose which of your limbs hang loose. (/slappy dangle)") {
                Says = () => System.Numerics.BitOperations.PopCount((uint)(config.DangleParts & LooseAll)) is var loose && loose == 1 ? "1 part" : $"{loose} parts" },

            new(Group.Character, "face", FontAwesomeIcon.Smile, "Face", Verb.Faces, null,
                () => config.IdleFace != 0, idleFaceWindow.Toggle,
                "Choose an expression to wear. Pairs near you see it. (/slappy faces or /slappy face <name>)") { Says = () => IdleLookFor(config.IdleFace)?.Style.Name },
            new(Group.Character, "signs", FontAwesomeIcon.HandPaper, "Signs", Verb.Signs, null,
                () => signSelection.Mine.Kind != Gesture.None, signsWindow.Toggle,
                "Raise one or both hands to make a hand sign. (/slappy signs or /slappy sign <name>)") { Says = () => GestureNames[(int)signSelection.Mine.Kind] },
            new(Group.Character, "props", FontAwesomeIcon.GlassMartiniAlt, "RP Props", Verb.Props, null,
                () => props.AnyMine, rpWindow.Toggle,
                "Drinks, smokes, a news camera: hold them and use them. (/slappy props)") { Says = static () => "in hand" },
            new(Group.Character, "status", FontAwesomeIcon.CommentDots, "Status", Verb.Status, null,
                () => characterStatus.Mine != 0, characterStatus.Window.Toggle,
                "Show a status over your name: AFK, Chilling and more. Pairs near you see it too. (/slappy status or /slappy status <name>)") { Says = () => StatusLine.All[characterStatus.Mine].Name },
        ];
        Fun = Array.FindAll(tiles, t => t.Row == Group.Fun);
        OnBar = Array.FindAll(tiles, t => t.Row is Group.Fun or Group.Bar);
        Character = Array.FindAll(tiles, t => t.Row == Group.Character);
    }

    // (once a draw in the main window, ten times a second on the Quick Bar)
    internal void Refresh() { foreach(var tile in tiles) tile.Refresh(); }
}

/// <summary>The main window: what's going on now, everything there is to open, and sync.</summary>
internal sealed class SettingsWindow : Window {
    private readonly Lazy<MainPanel> panel;
    private readonly Func<string?> resting;
    private readonly Func<string> hookProblem;

    internal SettingsWindow(Lazy<MainPanel> panel, Func<string?> resting, Func<string> hookProblem) : base($"{PluginName}###GrabbySlappy") {
        this.panel = panel;
        this.resting = resting;
        this.hookProblem = hookProblem;
        // (as wide as it's dragged: the buttons go in as many columns as fit. Its height is what's in it; vertical resizing affects the open pair
        // list only. Ctrl + wheel scales everything.)
        Flags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
        Size = new Vector2(430, 420);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    internal void Open() => IsOpen = true;

    public override void PreDraw() => panel.Value.PreDraw();
    public override void OnOpen() => panel.Value.Open();

    public override void Draw() {
        var scroll = panel.Value.Draw(resting(), hookProblem());
        Flags = scroll ? Flags & ~ImGuiWindowFlags.NoScrollWithMouse : Flags | ImGuiWindowFlags.NoScrollWithMouse;
    }
}

/// <summary>What's in the main window: its sections in the order you've put them, the zoom, how big it is.</summary>
internal sealed class MainPanel(Settings config, KeyBindings bindings, MainTiles rows, RightNow rightNow, InteractionStop interactionStop,
    GhostPicture ghosts, Window introWindow, OptionsWindow optionsWindow, QuickBarWindow quickBarWindow, QuickBar quickBar,
    PairListView pairListView, SyncToolbar syncToolbar, Dictionary<string, RemotePlayer>.ValueCollection remotes,
    OnlineCount onlineCount, ServerLink serverLink, Action saveSettings) {
    private Func<RightNow.Row, bool>? showRow;
    private bool syncOpen;
    private Vector2 sizeLeast, sizeMost;
    private const float MinZoom = 0.7f, MaxZoom = 2.5f;
    private const string ZoomKey = "GrabbySlappy";   // (its entry in WindowZooms: the window's id, as the other windows' are)
    private float kept = -1f;      // (how big it's drawn - Ctrl + the wheel; -1: not read from the config yet)
    private double scaleNoticeUntil;
    private string scalePercent = string.Empty;

    // Use the previous frame's measured bounds when dragging a window edge.
    internal void PreDraw() {
        if(sizeMost.X > 0f) ImGui.SetNextWindowSizeConstraints(sizeLeast, sizeMost);
    }

    // (sync: folded away each time the window opens)
    internal void Open() {
        syncOpen = false;
        lastSyncState = null;
        draftOrder = null;
        draggingSection = -1;
        // (the first time: the introduction over it)
        if(!config.IntroSeen) introWindow.IsOpen = true;
    }

    internal bool Draw(string? resting, string hookProblem) {
        var style = ImGui.GetStyle();
        Notices(resting);
        var left = ImGui.GetCursorPosX();
        var padding = style.WindowPadding;
        var size = ImGui.GetWindowSize();
        var changed = pairListView.BeginFrame(size.Y, ImGui.IsMouseDown(ImGuiMouseButton.Left));
        changed |= UpdateZoom();
        using var windowZoom = new WindowZoom(kept);
        ImGui.SetWindowFontScale(1f);
        using var zoomed = SharpFonts.Begin(kept);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, style.FramePadding * kept);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, style.ItemSpacing * kept);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemInnerSpacing, style.ItemInnerSpacing * kept);
        ImGui.PushStyleVar(ImGuiStyleVar.CellPadding, style.CellPadding * kept);
        ImGui.PushStyleVar(ImGuiStyleVar.IndentSpacing, style.IndentSpacing * kept);
        ImGui.PushStyleVar(ImGuiStyleVar.GrabMinSize, style.GrabMinSize * kept);

        rows.Refresh();
        var widths = Measure(size.X - padding.X * 2);
        if(!string.IsNullOrEmpty(hookProblem)) {
            ExpressionNotice(widths.Layout, "Grabbing is off", hookProblem);
            ImGui.Spacing();
        }
        bindings.CaptureFromPopup();
        changed |= DrawSections(left, widths);
        if(changed) saveSettings();
        var scroll = Fit(size, padding, widths);
        ImGui.PopStyleVar(6);
        DrawScaleNotice();
        return scroll;
    }

    private void Notices(string? resting) {
        // (parts of the bone update that keep failing: left out for up to a minute, then tried again - FrameSteps.cs)
        if(resting is { Length: > 0 }) {
            ImGui.PushStyleColor(ImGuiCol.Text, Wait);
            ImGui.TextWrapped($"Paused after errors, tried again by itself: {resting}.");
            ImGui.PopStyleColor();
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("Everything else goes on. What went wrong is in /xllog.");
            ImGui.Spacing();
        }
        // (the last game closed with us in it: what was running, till it's clicked or the plugin's loaded again)
        if(CrashNote.Now is { Closed.Length: > 0 } crash && !ghosts.OffAfterCrash) {
            ImGui.PushStyleColor(ImGuiCol.Text, Wait);
            ImGui.TextWrapped(crash.Closed);
            ImGui.PopStyleColor();
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("Tell this if you report a crash. Click: hide it.");
            if(ImGui.IsItemClicked()) crash.Closed = string.Empty;
            ImGui.Spacing();
        }
        ghosts.PictureOffNotice(PluginTip.Text);
    }

    private bool UpdateZoom() {
        // (none kept yet: the size last picked for any window, as the other windows open)
        if(kept < 0) kept = Math.Clamp(config.WindowZooms.TryGetValue(ZoomKey, out var savedZoom) ? savedZoom : config.LastWindowZoom, MinZoom, MaxZoom);
        if(!ZoomDrag.Wheel(ref kept, MinZoom, MaxZoom)) return false;
        config.WindowZooms[ZoomKey] = config.LastWindowZoom = kept;
        scalePercent = $"{MathF.Round(kept * 100)}%";
        scaleNoticeUntil = ImGui.GetTime() + 1.4;
        return true;
    }

    private readonly record struct Widths(float Layout, float Least, float Most);

    // (one column of buttons at least, four at most: a row of the most there are in a section)
    private static float TileWidth => 150 * Scale;
    private static float Columns(int columns) => columns * TileWidth + (columns - 1) * TileGap;
    private static float TileGap => 4 * Scale;

    private static Widths Measure(float available) {
        var least = MathF.Max(Columns(1), 230 * Scale);
        var most = Columns(4);
        return new(Math.Clamp(available, least, most), least, most);
    }

    private bool DrawSections(float left, Widths widths) {
        var layout = widths.Layout;
        if(!MainLayout.Valid(config.SectionOrder)) config.SectionOrder = MainLayout.Default();
        var changed = draftOrder != null && EditBar(layout);
        var editing = draftOrder != null;
        var whole = draftOrder ?? config.SectionOrder;
        var order = MainLayout.Without(MainLayout.Without(whole, MainSection.Dps), MainSection.Together);   // (two of the full plugin's: not in this one)
        var origin = editing ? ImGui.GetCursorScreenPos() : default;
        Span<float> edges = stackalloc float[order.Length + 1];
        var moving = draggingSection;
        var target = moving;
        var nudgeFrom = -1;
        var nudgeBy = 0;
        var blend = 1f;
        if(editing) {
            edges[0] = 0;
            for(var i = 0; i < order.Length; i++)
                edges[i + 1] = edges[i] + editHeight[(int)order[i]];
            if(moving >= 0) {
                var mouse = ImGui.GetMousePos() - origin;
                if(mouse.X >= 0 && mouse.X <= layout && mouse.Y >= -BlockGap && mouse.Y <= edges[^1] + BlockGap)
                    target = MainLayout.DropIndex(edges, moving, mouse.Y - grabOffset);
            }
            blend = MainLayout.Blend(ImGui.GetIO().DeltaTime);
        }
        // Paint the lifted card last. Positions are relative to the window so scrolling remains independent.
        for(var pass = 0; pass < order.Length; pass++) {
            var i = pass;
            if(moving >= 0 && pass >= moving) i = pass == order.Length - 1 ? moving : pass + 1;
            var section = order[i];
            var key = (int)section;
            var start = Vector2.Zero;
            var hovered = false;
            var arrow = 0;
            if(editing) {
                var y = MainLayout.RowPosition(edges, i, moving, target);
                if(i == moving) {
                    y = Math.Clamp(ImGui.GetMousePos().Y - origin.Y - grabOffset, 0, MathF.Max(0, edges[^1] - editHeight[key]));
                } else if(editHeight[key] > 0) {
                    y = MainLayout.Slide(editY[key], y, blend);
                }
                editY[key] = y;
                start = origin + new Vector2(0, MathF.Round(y));
                var h = section == MainSection.Toolbar ? 34 * Scale : 48 * Scale;
                var centre = start + new Vector2(layout / 2, h / 2);
                var button = 26 * Scale;
                ImGui.PushID(key);
                for(var direction = -1; direction <= 1; direction += 2) {
                    if(i + direction < 0 || i + direction >= order.Length) continue;
                    ImGui.SetCursorScreenPos(centre + new Vector2(direction * GripOffset - button / 2, -button / 2));
                    if(ImGui.InvisibleButton(direction < 0 ? "##up" : "##down", new Vector2(button)) && moving < 0) {
                        nudgeFrom = i;
                        nudgeBy = direction;
                    }
                    if(ImGui.IsItemHovered()) arrow = direction;
                }
                ImGui.SetCursorScreenPos(start);
                ImGui.InvisibleButton("##move", new Vector2(layout, h));
                hovered = ImGui.IsItemHovered();
                if(ImGui.IsItemActive() && moving < 0) {
                    if(ImGui.IsMouseClicked(ImGuiMouseButton.Left)) grabOffset = ImGui.GetMousePos().Y - start.Y;
                    if(ImGui.IsMouseDragging(ImGuiMouseButton.Left)) draggingSection = i;
                }
                ImGui.PopID();
                ImGui.SetCursorScreenPos(start);
                if(i == moving) {
                    var draw = ImGui.GetWindowDrawList();
                    draw.AddRectFilled(start, start + new Vector2(layout, editHeight[key] - BlockGap),
                        ImGui.GetColorU32(ImGuiCol.WindowBg), Corner);
                }
            }

            ImGui.BeginDisabled(editing || (!config.Enabled && section != MainSection.Toolbar));
            changed |= DrawSection(order, i, left, widths.Layout);
            ImGui.EndDisabled();
            if(editing) {
                var height = ImGui.GetCursorScreenPos().Y - start.Y;
                editHeight[key] = height;
                if(moving < 0) edges[i + 1] = edges[i] + height;
                EditHandle(section, start, new Vector2(start.X + layout, start.Y + height - BlockGap),
                    hovered, moving == i, arrow, i, order.Length);
            }
        }
        if(editing) {
            ImGui.SetCursorScreenPos(origin + new Vector2(0, edges[^1]));
            if(nudgeFrom >= 0) MainLayout.Move(whole, order[nudgeFrom], order[nudgeFrom + nudgeBy]);
            if(moving >= 0 && !ImGui.IsMouseDown(ImGuiMouseButton.Left)) {
                if(ImGui.IsMouseReleased(ImGuiMouseButton.Left)) MainLayout.Move(whole, order[moving], order[target]);
                draggingSection = -1;
            }
        }
        return changed;
    }

    private bool DrawSection(MainSection[] order, int index, float left, float layout) {
        switch(order[index]) {
            case MainSection.Toolbar:
                return CompactToolbar(layout, index == order.Length - 1);
            case MainSection.RightNow:
                return DrawRightNow(left, layout);
            case MainSection.Fun:
                // (two lists beside each other, or one under the other)
                if(layout < 2 * TileWidth + TileGap * 3) {
                    Tiles("Fun", rows.Fun, layout);
                    Tiles("Character", rows.Character, layout);
                    return false;
                }
                var half = MathF.Floor((layout - TileGap * 3) / 2);
                var top = ImGui.GetCursorScreenPos();
                Tiles("Fun", rows.Fun, half);
                var under = ImGui.GetCursorScreenPos().Y;
                ImGui.SetCursorScreenPos(top + new Vector2(layout - half, 0));
                Tiles("Character", rows.Character, half);
                ImGui.SetCursorScreenPos(new Vector2(top.X, MathF.Max(under, ImGui.GetCursorScreenPos().Y)));
                return false;
            case MainSection.Sync:
                return DrawSyncCard(layout);
            default:
                return false;
        }
    }

    /// <summary>A section's buttons under its name: in as many columns as fit, each with what's on now at its right.</summary>
    private void Tiles(string title, IReadOnlyList<MainTiles.Tile> tiles, float width) {
        Label(title);
        var at = ImGui.GetCursorScreenPos();
        var columns = Math.Clamp((int)((width + TileGap) / (TileWidth + TileGap)), 1, tiles.Count);
        // (no button left alone on a row of its own: two and two, not three and one)
        if(columns == 3 && tiles.Count == 4) columns = 2;
        var size = new Vector2(MathF.Floor((width - (columns - 1) * TileGap) / columns), TileHeight);
        for(var i = 0; i < tiles.Count; i++) {
            ImGui.SetCursorScreenPos(at + new Vector2(i % columns, i / columns) * (size + new Vector2(TileGap)));
            Tile(title, tiles[i], size);
        }
        var lines = (tiles.Count + columns - 1) / columns;
        ImGui.SetCursorScreenPos(at + new Vector2(0, lines * (size.Y + TileGap) - TileGap + BlockGap));
    }

    private void Tile(string section, MainTiles.Tile t, Vector2 size) {
        var (waiting, missing) = t.Now();
        var lit = t.Lit || waiting;
        if(RowButton("##tile" + section + t.Id, waiting ? FontAwesomeIcon.Clock : t.Icon, t.Label, t.Lit ? t.Says?.Invoke() : null, size, lit) && !quickBar.Dragging) t.Do();   // (dragged to the Quick Bar and back: not a click)
        quickBar.DragFrom("main:" + t.Id);
        if(ImGui.IsItemHovered()) {
            var key = t.Combo(config);
            var target = t.OnTarget ? Targets.Target : null;
            var heading = target == null ? t.Label : $"{t.Label} - Target: {target.Name.TextValue}";
            var detail = waiting ? "Waiting for a response.\n" + t.Tip : missing ? "Select a target first.\n" + t.Tip : t.Tip;
            var menu = t.Key == null ? "Command" : "Keybind and command";
            if(key != 0) PluginTip.Show(heading, detail, (t.Label, "LMB"), ("Keybind", ComboLabel(key)), (menu, "RMB"));
            else PluginTip.Show(heading, detail, (t.Label, "LMB"), (menu, "RMB"));
        }
        bindings.BindPopup(t.Id, t.Label, t.Key, t.Command, t.KeyTip);
    }

    /// <summary>What's on now, each with an x that ends it, and the button that ends it all.</summary>
    private bool DrawRightNow(float left, float layout) {
        var draw = ImGui.GetWindowDrawList();
        draw.ChannelsSplit(2);
        draw.ChannelsSetCurrent(1);
        var at = ImGui.GetCursorScreenPos();
        var pad = 8 * Scale;
        var stop = new Vector2(ImGui.CalcTextSize("Stop all").X + 20 * Scale, 24 * Scale);
        ImGui.SetCursorScreenPos(at + new Vector2(0, pad));
        var top = ImGui.GetCursorPosY();
        nowLeft = left + pad + 2 * Scale;
        nowRight = left + layout - pad - stop.X - 10 * Scale;
        ImGui.Indent(pad + 2 * Scale);
        var summary = rightNow.Rows(showRow ??= NowRow);
        if(!summary.Active) {
            ImGui.SetCursorPosY(top + (stop.Y - ImGui.GetTextLineHeight()) / 2);
            ImGui.TextColored(Muted, "Nothing going on");
        }
        ImGui.Unindent(pad + 2 * Scale);
        var end = MathF.Max(ImGui.GetCursorPosY() - ImGui.GetStyle().ItemSpacing.Y, top + stop.Y);
        ImGui.SetCursorPos(new Vector2(left + layout - pad - stop.X, top));
        if(StopButton(stop, summary.Active)) {
            interactionStop.StopAll("settings button");
            Say($"[{PluginName}] Stopped everything.");
        }
        if(ImGui.IsItemHovered()) PluginTip.Show("Stop all", "Puts away the phone and props, lowers signs, and ends games and fights. (/slappy stop)", ("Stop all", "LMB"));
        ImGui.SetCursorPosY(end);
        var bottom = ImGui.GetCursorScreenPos().Y + pad;
        draw.ChannelsSetCurrent(0);
        draw.AddRectFilled(at, new Vector2(at.X + layout, bottom), ImGui.GetColorU32(Sunk), Corner);
        draw.ChannelsMerge();
        ImGui.SetCursorScreenPos(new Vector2(at.X, bottom + BlockGap));
        return summary.Changed;
    }

    private bool DrawSyncCard(float layout) {
        // (its row the same folded or not - how many pairs near you, connected and how many online; unfolded: the settings under it)
        CompactSync(layout);
        if(!syncOpen) return false;
        var changed = false;
        // (in one column as wide as the window's inside: what runs to the edge stops there)
        ImGui.PushStyleVar(ImGuiStyleVar.CellPadding, new Vector2(0, 0));
        var fitted = ImGui.BeginTable("##synccard", 1, ImGuiTableFlags.None, new Vector2(layout, 0));
        ImGui.PopStyleVar();
        if(fitted) {
            ImGui.TableNextColumn();
            changed |= syncToolbar.DrawSyncSettings();
            ImGui.EndTable();
        }
        ImGui.Dummy(new Vector2(0, BlockGap - ImGui.GetStyle().ItemSpacing.Y));
        return changed;
    }

    private bool Fit(Vector2 size, Vector2 padding, Widths widths) {
        // Subtract only the list viewport. Cards above and below Sync keep their measured heights.
        var view = ImGui.GetMainViewport();
        var tall = ImGui.GetCursorPosY() + padding.Y;
        var scroll = tall > view.Size.Y && !ImGui.GetIO().KeyCtrl;
        var wanted = new Vector2(MathF.Round(widths.Layout + padding.X * 2), MathF.Round(MathF.Min(tall, view.Size.Y)));
        var bounds = pairListView.Measure(tall, view.Size.Y);
        sizeLeast = new Vector2(MathF.Ceiling(widths.Least + padding.X * 2), bounds.Min);
        sizeMost = new Vector2(MathF.Ceiling(widths.Most + padding.X * 2), bounds.Max);
        if(MathF.Abs(size.X - wanted.X) > 1f || size.Y != wanted.Y) {
            // (only a side that's really off - the width as it was dragged, else it creeps a pixel each time)
            ImGui.SetWindowSize(new Vector2(MathF.Abs(size.X - wanted.X) > 1f ? wanted.X : size.X, wanted.Y));
            // (made wider - Dalamud's text made bigger, say - on the screen before: moved left just enough to stay on it)
            var at = ImGui.GetWindowPos();
            var right = view.Pos.X + view.Size.X;
            if(wanted.X > size.X + 1f && at.X + size.X <= right + 1f && at.X + wanted.X > right)
                ImGui.SetWindowPos(new Vector2(MathF.Max(view.Pos.X, right - wanted.X), at.Y));
        }
        return scroll;
    }

    private void DrawScaleNotice() {
        var remaining = scaleNoticeUntil - ImGui.GetTime();
        if(remaining <= 0) return;
        const string title = "Size";
        var alpha = MathF.Min(1f, (float)remaining / 0.25f);
        var pos = ImGui.GetWindowPos();
        var size = ImGui.GetWindowSize();
        var center = pos + size / 2;
        var font = ImGui.GetFontSize();
        // Keep the notice readable even when the window itself is zoomed out.
        var unit = MathF.Min(20 * Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale, MathF.Min(size.X / 14, size.Y / 6));
        var titleScale = unit / font;
        var numberScale = titleScale * 2.2f;
        var width = MathF.Max(ImGui.CalcTextSize(title).X * titleScale, ImGui.CalcTextSize(scalePercent).X * numberScale);
        var half = new Vector2(width / 2 + unit, 2.25f * unit);
        var draw = ImGui.GetForegroundDrawList(ImGui.GetWindowViewport());
        draw.PushClipRect(pos, pos + size, true);
        draw.AddRectFilled(pos, pos + size, ImGui.GetColorU32(new Vector4(0, 0, 0, 0.5f * alpha)), ImGui.GetStyle().WindowRounding);
        draw.AddRectFilled(center - half, center + half, ImGui.GetColorU32(Ground with { W = 0.95f * alpha }), Corner);
        BigText(draw, center - new Vector2(ImGui.CalcTextSize(title).X * titleScale / 2, 1.7f * unit),
            title, new Vector4(1, 1, 1, alpha), titleScale);
        BigText(draw, center - new Vector2(ImGui.CalcTextSize(scalePercent).X * numberScale / 2, 0.45f * unit),
            scalePercent, Accent with { W = alpha }, numberScale);
        draw.PopClipRect();
    }

    private MainSection[]? draftOrder;

    private int draggingSection = -1;
    private float grabOffset;
    private readonly float[] editHeight = new float[(int)MainSection.Sync + 1];
    private readonly float[] editY = new float[(int)MainSection.Sync + 1];
    private static float GripOffset => MathF.Max(56 * Scale, ImGui.CalcTextSize("Right now").X / 2 + 24 * Scale);

    private bool EditBar(float width) {
        var top = ImGui.GetCursorScreenPos();
        var gap = 5 * Scale;
        var height = MathF.Max(26 * Scale, ImGui.GetFrameHeight());
        var labelWidth = ImGui.CalcTextSize("Edit layout").X;
        var full = ImGui.CalcTextSize("Cancel").X + 40 * Scale;
        var names = width >= labelWidth + full * 3 + gap * 5;
        var size = new Vector2(names ? full : height, height);
        var buttons = size.X * 3 + gap * 2;
        var draw = ImGui.GetWindowDrawList();
        var text = top + new Vector2(0, (height - ImGui.GetFontSize()) / 2);
        draw.AddText(text, ImGui.GetColorU32(Soft), "Edit layout");
        const string hint = "Drag sections to reorder";
        if(width > labelWidth + ImGui.CalcTextSize(hint).X + buttons + gap * 6)
            draw.AddText(text + new Vector2(labelWidth + gap * 3, 0), ImGui.GetColorU32(Muted), hint);
        ImGui.SetCursorScreenPos(top + new Vector2(width - buttons, 0));
        if(ActionTile("layoutReset", FontAwesomeIcon.Redo, names ? "Reset" : null, size, false, Amber, AmberLit, coloured: true))
            draftOrder = MainLayout.Default();
        if(ImGui.IsItemHovered()) PluginTip.Action("Restore default order");
        ImGui.SameLine(0, gap);
        var cancel = ActionTile("layoutCancel", FontAwesomeIcon.Times, names ? "Cancel" : null, size, false, Coral, CoralLit, coloured: true);
        if(ImGui.IsItemHovered()) PluginTip.Action("Discard changes");
        ImGui.SameLine(0, gap);
        var save = ActionTile("layoutSave", FontAwesomeIcon.Save, names ? "Save" : null, size, true, Sky, Sky);
        if(ImGui.IsItemHovered()) PluginTip.Action("Save layout");
        if(save) config.SectionOrder = draftOrder!;
        if(save || cancel) {
            draftOrder = null;
            draggingSection = -1;
        }
        ImGui.SetCursorScreenPos(top + new Vector2(0, height + BlockGap));
        return save;
    }

    private static void EditHandle(MainSection section, Vector2 start, Vector2 end, bool hovered, bool dragging,
        int arrow, int index, int count) {
        var label = section switch {
            MainSection.Toolbar => "Toolbar",
            MainSection.RightNow => "Right now",
            MainSection.Fun => "Buttons",
            _ => "Sync"
        };
        var colour = dragging || hovered ? Accent : Soft;
        // A child window (the pair list) renders above the main draw list.
        var draw = dragging ? ImGui.GetForegroundDrawList(ImGui.GetWindowViewport()) : ImGui.GetWindowDrawList();
        if(dragging) {
            var window = ImGui.GetWindowPos();
            draw.PushClipRect(window + new Vector2(0, ImGui.GetFrameHeight()), window + ImGui.GetWindowSize(), true);
        }
        var hot = hovered || dragging;
        var radius = Corner;
        draw.AddRectFilled(start, end, ImGui.GetColorU32(Ground with { W = hot ? 0.45f : 0.7f }), radius);
        draw.AddRect(start, end, ImGui.GetColorU32(colour with { W = hot ? 1f : 0.42f }), radius, ImDrawFlags.None, (hot ? 2 : 1) * Scale);
        var centre = new Vector2((start.X + end.X) / 2, start.Y + (section == MainSection.Toolbar ? 17 * Scale : 24 * Scale));
        var size = ImGui.CalcTextSize(label);
        var offset = GripOffset;
        var half = new Vector2(offset + 13 * Scale, 13 * Scale);
        draw.AddRectFilled(centre - half, centre + half, ImGui.GetColorU32(dragging ? colour : Ground), Corner);
        var tint = dragging ? OnAccent : colour;
        var ink = ImGui.GetColorU32(tint);
        for(var x = 0; x < 2; x++)
            for(var y = -1; y <= 1; y++)
                draw.AddCircleFilled(centre + new Vector2(-size.X / 2 + (x * 4 - 9) * Scale, y * 4 * Scale), 1.3f * Scale, ink, 8);
        draw.AddText(centre - size / 2 + new Vector2(6 * Scale, 0), ink, label);
        for(var direction = -1; direction <= 1; direction += 2) {
            var point = centre + new Vector2(direction * offset, 0);
            var enabled = index + direction >= 0 && index + direction < count;
            if(arrow == direction) draw.AddCircleFilled(point, 11 * Scale, ImGui.GetColorU32(tint with { W = 0.25f }));
            IconText(draw, point, direction < 0 ? FontAwesomeIcon.ChevronUp : FontAwesomeIcon.ChevronDown,
                enabled ? tint : tint with { W = 0.2f }, 0.76f);
        }
        if(dragging) draw.PopClipRect();
        if(hot && arrow == 0) ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeAll);
    }

    private bool CompactToolbar(float layout, bool footer) {
        var top = ImGui.GetCursorScreenPos();
        var height = 26 * Scale;
        // (on / off: the whole plugin)
        ImGui.SetCursorScreenPos(top + new Vector2(0, (height - ImGui.GetFrameHeight()) / 2));
        var changed = UiToggle((config.Enabled ? "On" : "Off") + "##compacton", ref config.Enabled);
        Tip($"Turns {PluginName} on or off. (version {BuildVersion})");
        const int count = 4;
        var gap = 2 * Scale;
        ImGui.SetCursorScreenPos(top + new Vector2(layout - count * height - (count - 1) * gap, 0));
        if(GlyphButton("layout", FontAwesomeIcon.Edit, height)) {
            Array.Clear(editHeight);
            draftOrder = (MainSection[])config.SectionOrder.Clone();
        }
        if(ImGui.IsItemHovered()) PluginTip.Action("Edit layout");
        ImGui.SameLine(0, gap);
        if(GlyphButton("quickbar", FontAwesomeIcon.GripHorizontal, height, config.QuickBar.On)) quickBar.Toggle();
        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) quickBarWindow.OpenFor(-1);
        if(ImGui.IsItemHovered()) PluginTip.Show(null, null, (config.QuickBar.On ? "Hide the Quick Bar" : "Show the Quick Bar", "LMB"), ("Quick Bar settings", "RMB"));
        ImGui.SameLine(0, gap);
        if(GlyphButton("keys", FontAwesomeIcon.Keyboard, height)) optionsWindow.ShowKeys();
        if(ImGui.IsItemHovered()) PluginTip.Action("Keybinds");
        ImGui.SameLine(0, gap);
        if(GlyphButton("settings", FontAwesomeIcon.Cog, height)) optionsWindow.Toggle();
        if(ImGui.IsItemHovered()) PluginTip.Action("Settings");
        ImGui.SetCursorScreenPos(new Vector2(top.X, top.Y + height + (footer ? 0 : BlockGap)));
        return changed;
    }

    private string? lastSyncState, lastOnlineCount;
    private string connectedLabel = "Connected";
    private double? syncTransitionStart;

    /// <summary>The folded Sync: how many pairs are near you, and the connection at the right.</summary>
    private void CompactSync(float width) {
        var draw = ImGui.GetWindowDrawList();
        var rowAt = ImGui.GetCursorScreenPos();
        var near = 0;
        foreach(var remote in remotes) if(remote.Owner != 0) near++;
        var height = TileHeight;
        var size = new Vector2(width, height);
        if(ImGui.InvisibleButton("##syncrow", size) && draftOrder == null) syncOpen = !syncOpen;
        draw.AddRectFilled(rowAt, rowAt + size, ImGui.GetColorU32(ImGui.IsItemHovered() ? RaisedOver : Raised), Corner);
        IconText(draw, rowAt + new Vector2(17 * Scale, height / 2), FontAwesomeIcon.Wifi, Muted, 0.9f);
        var words = (height - ImGui.GetTextLineHeight()) / 2;
        draw.AddText(rowAt + new Vector2(34 * Scale, words), ImGui.GetColorU32(Soft), "Sync");
        if(near > 0) draw.AddText(rowAt + new Vector2(34 * Scale + ImGui.CalcTextSize("Sync  ").X, words), ImGui.GetColorU32(Muted), $"{near} nearby");
        IconText(draw, rowAt + new Vector2(width - 15 * Scale, height / 2), syncOpen ? FontAwesomeIcon.ChevronUp : FontAwesomeIcon.ChevronDown, Muted, 0.7f);
        var enabled = config.Enabled && config.SyncEnabled;
        if(enabled) onlineCount.KeepOnlineCount();
        var state = !config.Enabled ? "Off" : !config.SyncEnabled ? "Offline" : serverLink.SyncStatus;
        if(state == "Off" && config.Enabled) state = "Offline";
        var connected = state == "Connected";
        var pending = state is "Connecting..." or "Signing in...";
        var now = ImGui.GetTime();
        if(state != lastSyncState) {
            // The first visible frame establishes a baseline, including after a reconnect while hidden.
            syncTransitionStart = lastSyncState == null ? null : now;
            lastSyncState = state;
        }
        if(connected) {
            var count = onlineCount.Text;
            if(count != lastOnlineCount) {
                lastOnlineCount = count;
                connectedLabel = count.Length > 0 ? count : "Connected";
            }
        }
        var status = connected ? connectedLabel : state;
        var offline = state == "Offline";
        var colour = !enabled || offline ? Muted : connected ? Good : Wait;
        // Reserve the entire ellipsis so the label and spinner stay in place.
        var room = width - 30 * Scale - 52 * Scale - ImGui.CalcTextSize("Sync").X;
        if(ImGui.CalcTextSize(status).X > room) {   // (a narrow window)
            while(status.Length > 1 && ImGui.CalcTextSize(status + "...").X > room) status = status[..^1];
            status += "...";
        }
        var said = ImGui.CalcTextSize(status);
        var textAt = rowAt + new Vector2(width - 30 * Scale - said.X, (height - said.Y) / 2);
        var centre = textAt + new Vector2(-9 * Scale, said.Y / 2);
        var elapsed = (float)(now - syncTransitionStart.GetValueOrDefault());
        if(pending) {
            var phase = (int)(elapsed * 4) % 3;
            status = (state, phase) switch {
                ("Connecting...", 0) => "Connecting.",
                ("Connecting...", 1) => "Connecting..",
                ("Signing in...", 0) => "Signing in.",
                ("Signing in...", 1) => "Signing in..",
                _ => state
            };
            var angle = elapsed * MathF.Tau;
            draw.PathArcTo(centre - new Vector2(2 * Scale, 0), 5 * Scale, angle, angle + 1.45f * MathF.PI, 16);
            draw.PathStroke(ImGui.GetColorU32(colour), ImDrawFlags.None, 2 * Scale);
        } else draw.AddCircleFilled(centre, 3.5f * Scale, ImGui.GetColorU32(colour));
        // Only the main window's Sync label animates. A count refresh never restarts it.
        var duration = pending ? 0.24f : 0.75f;
        var reveal = syncTransitionStart.HasValue && (pending || connected || offline) && elapsed < duration;
        if(reveal) {
            var t = Math.Clamp(elapsed / duration, 0f, 1f);
            var progress = t * t * (3 - 2 * t);
            if(!pending) {
                var radius = offline ? 12 - 8 * t : 4 + 8 * t;
                draw.AddCircle(centre, radius * Scale, ImGui.GetColorU32(colour with { W = 1 - t }), 24, 1.5f * Scale);
            }
            draw.PushClipRect(textAt - new Vector2(Scale), textAt + new Vector2(said.X * progress, said.Y + Scale), true);
        }
        draw.AddText(textAt, ImGui.GetColorU32(connected ? Muted : colour), status);
        if(reveal) draw.PopClipRect();
        ImGui.SetCursorScreenPos(rowAt + new Vector2(0, height + BlockGap));
    }

    // ---------------------------------------------------------------- right now: its rows

    private float nowLeft, nowRight;   // (where the rows fit beside Stop all)

    /// <summary>One row: what, the rest - and an x if it can end.</summary>
    private bool NowRow(RightNow.Row row) {
        var line = ImGui.GetFrameHeight();
        var at = ImGui.GetCursorScreenPos();
        var draw = ImGui.GetWindowDrawList();
        draw.AddCircleFilled(at + new Vector2(3 * Scale, line / 2), 3 * Scale, ImGui.GetColorU32(Accent), 12);
        ImGui.SetCursorScreenPos(at + new Vector2(13 * Scale, 0));
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(row.What);
        ImGui.SameLine(0, 8 * Scale);
        ImGui.PushTextWrapPos(nowRight - line);
        ImGui.PushStyleColor(ImGuiCol.Text, Muted);
        ImGui.TextUnformatted(row.Rest);
        ImGui.PopStyleColor();
        ImGui.PopTextWrapPos();
        if(row.EndId == null) return false;
        ImGui.SameLine(0, 4 * Scale);
        var ended = GlyphButton(row.EndId, FontAwesomeIcon.Times, line);
        Tip(row.EndTip);
        return ended;
    }
}

/// <summary>What's on now: a fight, the phone, props, loose limbs.</summary>
internal sealed class RightNow(Settings config, HandModes handModes, Fight fight, PropDoings propDoings, Phone phone, Carrying carrying, HeldHands heldHands, Minions minions) {
    internal readonly record struct Row(string What, string Rest, string? EndId = null, string EndTip = "Stop");
    internal readonly record struct Summary(bool Active, bool Changed);

    internal Summary Rows(Func<Row, bool> show) {
        var active = false;
        if(fight.On) {
            if(show(new("Fight", "in a fight", "fightnow"))) fight.FightCommand("leave");
            active = true;
        }
        if(heldHands.Who() is { } hand) {
            if(show(new("Holding hands", hand, "handsnow", "Let go"))) heldHands.LetGo();
            active = true;
        }
        if(carrying.Who() is { } carry) {
            if(show(new(carrying.CarriedBy != 0 ? "Carried" : "Carrying", carry, "carrynow", carrying.CarriedBy != 0 ? "Get down" : "Put down"))) { if(carrying.CarriedBy != 0) carrying.GetDown(); else carrying.StopAll("everyone put down."); }
            active = true;
        }
        if(minions.Who() is { } minion) {
            if(show(new("Minion", minion, "minionnow", "Put down"))) minions.PutDown();
            active = true;
        }
        if(phone.IsOut) {
            if(show(new("Phone", "in your hand", "phonenow", "Put away"))) phone.PutAway();
            active = true;
        }
        if(propDoings.RpMineNamed() is { Length: > 0 } props) {
            if(show(new("Props", props, "propsnow", "Put away"))) propDoings.PutPropsAway(false);
            active = true;
        }
        if(handModes.Locked) {
            if(show(new("Hand lock", "your hands stay where they are", "locknow", "Let go"))) handModes.LetGo();
            active = true;
        }
        var changed = false;
        if((config.DangleParts & LooseAll) != 0) {
            if(show(new("Dangle", "limbs hanging loose", "danglenow"))) {
                config.DangleParts = 0;
                changed = true;
            }
            active = true;
        }
        return new(active, changed);
    }
}

/// <summary>Stop all and /slappy stop: ends what's going on and puts your character back, but for what's set to be kept.</summary>
internal sealed class InteractionStop(Settings config, PropDoings propDoings, Signs signs,
    WornFace wornFace, Fight fight, Action<string> letGo, Phone phone, MouseOwner mouseOwner, SignEdits signEdits, Action save) {
    /// <summary>The main window's Stop all and /slappy stop.</summary>
    internal void StopAll(string why) {
        letGo(why);
        phone.PutAway();
        propDoings.PutPropsAway();
        // (your sign and your face too - unless they're set to be kept)
        if(!config.PreserveSign) signs.LowerSign();
        if(!config.PreserveEmotion && (config.IdleFace != 0 || config.IdleFaceMouth != 0)) {
            wornFace.Wear(0);
            config.IdleFaceMouth = 0;
            save();
        }
        // (the limbs stop hanging loose - all of them)
        if((config.DangleParts & LooseAll) != 0 && !config.PermaDangle) { config.DangleParts = 0; save(); }
        if(fight.On) fight.FightCommand("leave");
    }

    internal void Command(string arg) {
        StopAll("/slappy " + arg.ToLowerInvariant());
        Say($"[{PluginName}] Stopped everything.");
    }

    /// <summary>What of your own look ends with the character, or with the plugin turned off: not what's set to be kept.</summary>
    internal void ResetCharacterEffects(bool sessionEnding) {
        var oldFace = config.IdleFace;
        ClearCharacterSelections(sessionEnding);
        if(!signEdits.SavePending() && config.IdleFace != oldFace) save();
    }

    private void ClearCharacterSelections(bool sessionEnding) {
        mouseOwner.Clear();
        if(sessionEnding || !config.PreserveSign) signs.LowerSign();
        if(!config.PreserveEmotion) config.IdleFace = config.IdleFaceMouth = 0;
    }
}

/// <summary>Draws keybind capture buttons and right-click popups for the tiles.</summary>
internal sealed class KeyBindings(Settings config, Keys keys, Action save) {
    // (a key set from a popup: catch it even with the keybinds tab closed, and wait for the mouse to let go)
    internal void CaptureFromPopup() {
        if((keys.Capturing != 0 || keys.CaptureMouseGuard > 0) && keys.UpdateKeyCapture(config)) save();
    }

    /// <summary>The button just drawn, right-clicked: its keybind (set it there) and its command.</summary>
    internal void BindPopup(string id, string name, KeyList.Row? key, string command, string keyTip = "") {
        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) ImGui.OpenPopup("##bind" + id);
        if(!PluginTip.BeginPopup("##bind" + id)) return;
        ImGui.TextColored(Soft, name);
        ImGui.Separator();
        if(key != null && ImGui.BeginTable("##bindtable" + id, 4, ImGuiTableFlags.SizingFixedFit)) {
            ImGui.TableSetupColumn("what", ImGuiTableColumnFlags.WidthFixed, 70 * Scale);
            ImGui.TableSetupColumn("key", ImGuiTableColumnFlags.WidthFixed, 170 * Scale);
            ImGui.TableSetupColumn("mode", ImGuiTableColumnFlags.WidthFixed, 1);
            ImGui.TableSetupColumn("clear", ImGuiTableColumnFlags.WidthFixed);
            var changed = KeyRow(key, "Keybind", keyTip);
            ImGui.EndTable();
            if(changed) save();
        } else ImGui.TextColored(Muted, "No keybind available.");
        if(command.Length > 0) {
            ImGui.Spacing();
            ImGui.TextColored(Muted, "Command:");
            ImGui.SameLine();
            ImGui.TextUnformatted(command);
            ImGui.SameLine();
            if(ImGui.SmallButton("Copy##bindcopy" + id)) ImGui.SetClipboardText(command);
        }
        PluginTip.EndPopup();
    }

    private readonly Dictionary<int,(int Combo, string Label)> bindingLabels = new();

    internal void BindingButton(int which, int key, float width) {
        var capturing = keys.Capturing == which;
        if(!bindingLabels.TryGetValue(which,out var cached) || cached.Combo != key)
            bindingLabels[which] = cached = (key, ComboLabel(key) + $"###Key{which}");
        var shown = capturing ? (keys.CapturingSoFar != 0 ? ComboLabel(keys.CapturingSoFar) + " + ..." : "Press keys... (Esc to cancel)") + $"###Key{which}" : cached.Label;
        if(ImGui.Button(shown, new Vector2(width, 0)) && keys.CaptureMouseGuard <= 0)
            keys.Capture(capturing ? 0 : which);
    }

    private bool KeyRow(KeyList.Row binding, string label, string tip) {
        var which = binding.Number;
        ref var key = ref binding.Field(config);
        var changed = false;
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(label);
        if(ImGui.IsItemHovered()) PluginTip.Text(tip);
        ImGui.TableNextColumn();
        // (the crouch key, the kiss key: only half of it - the other half's what goes with it, greyed out: the wheel,
        // the left hand's button)
        var after = binding.With is Extra.Wheel or Extra.LeftHand;
        var keyWidth = after ? (ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize("+").X - ImGui.GetStyle().ItemSpacing.X * 2) / 2 : -1;
        // (the undress key, the carry key: the other way round - what goes with it first, greyed out: the grab key held
        // on someone; your target)
        if(binding.With is Extra.Grab or Extra.Target) {
            var half = (ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize("+").X - ImGui.GetStyle().ItemSpacing.X * 2) / 2;
            ImGui.BeginDisabled();
            ImGui.Button((binding.With == Extra.Grab ? "Grab" : "Target") + $"###with{which}", new Vector2(half, 0));
            ImGui.EndDisabled();
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("+");
            ImGui.SameLine();
            keyWidth = -1;
        }
        BindingButton(which,key,keyWidth);
        if(after) {
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("+");
            ImGui.SameLine();
            ImGui.BeginDisabled();
            ImGui.Button((binding.With == Extra.Wheel ? "Scroll Wheel" : ComboLabel(config.LeftHandKey)) + $"###with{which}", new Vector2(-1, 0));
            ImGui.EndDisabled();
        }
        ImGui.TableNextColumn();
        // held down only while held, or pressed once on / once off
        if(binding.Toggle is { } mode) {
            ref var toggle = ref mode(config);
            if(ImGui.Button((toggle ? "Toggle" : "Hold") + $"###Mode{which}", new Vector2(-1, 0))) { toggle = !toggle; changed = true; }
            if(ImGui.IsItemHovered()) PluginTip.Text("Hold: active while held. Toggle: press once to turn on, again to turn off. Click to switch.");
        }
        ImGui.TableNextColumn();
        if(binding.Clearable && key != 0) {
            if(ImGui.SmallButton($"Clear##clear{which}")) { key = 0; changed = true; }
        }
        // (unset, or one that can't be: back to what it starts as)
        else if(binding.Field(SettingsDefaults) is var start and not 0 && key != start && ImGui.SmallButton($"Reset##reset{which}")) { key = start; changed = true; }
        return changed;
    }
}

internal sealed partial class Keys {
    private int keysDrawnFrame;
    internal int CapturingSoFar { get; private set; }

    // (several windows can take a key in the same frame)
    internal bool UpdateKeyCapture(Settings target) {
        if(keysDrawnFrame == ImGui.GetFrameCount()) return false;
        keysDrawnFrame = ImGui.GetFrameCount();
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
