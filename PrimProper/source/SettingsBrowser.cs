using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using static GrabbySlappy.Look;

namespace GrabbySlappy;

internal sealed partial class OptionsWindow {
    private string search = "", indexed = "";
    private readonly List<Option> matches = new();
    private readonly List<Option> visible = new();
    private readonly HashSet<string> expanded = new();
    private bool modified, scrollTop, drawer, navigationChanged;
    private Page? resetPage;
    private double fadeStart = -1;
    private string? pendingReset;
    private bool savePending;

    internal void FlushChanges() {
        if(!savePending && !navigationChanged) return;
        save();
        savePending = navigationChanged = false;
        TellChanges();
    }

    public override void OnClose() => FlushChanges();

    private Page Current {
        get {
            var id = mainConfig.SettingsPage;
            foreach(var p in Pages) if(p.Label == id) return p.Page;
            return Page.General;
        }
    }

    private void Navigate(Page page) {
        var c = mainConfig;
        var target = Info(page);
        if(c.SettingsPage != target.Label) {
            c.SettingsPage = target.Label;
            navigationChanged = true;
        }
        if(c.ClosedSettingsChapters.Remove(target.Chapter)) navigationChanged = true;
        drawer = modified = false;
        resetPage = null;
        pendingReset = null;
        search = "";
        scrollTop = true;
    }

    private void SearchChanged() {
        if(indexed == search) return;
        indexed = search;
        FindSettings(search);
        fadeStart = ImGui.GetTime();
        resetPage = null;
        pendingReset = null;
        scrollTop = true;
    }

    public override void Draw() {
        using var style = new PanelStyle();
        DrawSettings();
    }

    private static float OverviewWidth(float ems) => ems < 33 ? 3 : Math.Clamp(ems * 0.22f,10,12);

    private void DrawSettings() {
        var c = mainConfig;
        if(keys.Capturing != 0 || keys.CaptureMouseGuard > 0) updateKeyCapture(c);
        var changed = false;
        var frame = ImGui.GetFrameHeight();
        var gap = ImGui.GetStyle().ItemSpacing.X;
        var available = ImGui.GetContentRegionAvail().X;
        var panelWidth = c.HideSettingsOverview ? 0 : OverviewWidth(available / Em) * Em;
        var narrow = available - panelWidth < 33 * Em;
        if(!narrow) drawer = false;
        if(narrow) {
            if(IconButton("##menu", FontAwesomeIcon.Bars, "Browse chapters", drawer)) {
                drawer = !drawer;
            }
            ImGui.SameLine();
        }
        ImGui.SetNextItemWidth(MathF.Max(4 * Em, ImGui.GetContentRegionAvail().X - 3 * (frame + gap)));
        if(UiFonts.TextBox("##settingsSearch", "Search settings...", ref search, 128)) drawer = false;
        ImGui.SameLine();
        if(IconButton("##clear", FontAwesomeIcon.Times, "Clear search")) {
            search = "";
            drawer = false;
        }
        ImGui.SameLine();
        if(IconButton("##modified", FontAwesomeIcon.Filter, modified ? "Show all settings" : "Show modified settings", modified)) {
            modified = !modified;
            drawer = false;
            scrollTop = true;
            resetPage = null;
        }
        ImGui.SameLine();
        if(IconButton("##overview",FontAwesomeIcon.InfoCircle,c.HideSettingsOverview ? "Show connection and support" : "Hide connection and support",!c.HideSettingsOverview)) {
            c.HideSettingsOverview = !c.HideSettingsOverview;
            changed = true;
        }
        var side = panelWidth > 0 && !drawer;
        var showingChapters = narrow && drawer;
        SearchChanged();
        ImGui.Separator();
        if(!narrow || drawer) {
            if(ImGui.BeginChild("##chapters", new Vector2(narrow ? 0 : 11.6f * Em, 0), false))
                changed |= Sidebar(c);
            ImGui.EndChild();
            if(!narrow) ImGui.SameLine();
        }
        if(!showingChapters) {
            if(ImGui.BeginChild("##options", new Vector2(side ? -(panelWidth + gap) : 0,0), false)) {
                if(scrollTop) { ImGui.SetScrollY(0); scrollTop = false; }
                changed |= Content(c);
            }
            ImGui.EndChild();
        }
        if(side) {
            ImGui.SameLine();
            if(ImGui.BeginChild("##overviewPanel",Vector2.Zero,false)) Overview(c);
            ImGui.EndChild();
        }
        if(changed) {
            savePending = true;
        }
        // Sliders update live. Persist the final value once when the drag ends.
        if(!ImGui.IsMouseDown(ImGuiMouseButton.Left)) FlushChanges();
    }

    private bool Sidebar(Settings c) {
        var changed = false;
        var current = Current;
        var last = "";
        foreach(var p in Pages) {
            if(last != p.Chapter) {
                last = p.Chapter;
                ImGui.Spacing();
                var closed = c.ClosedSettingsChapters.Contains(last);
                if(NavItem(last, FontAwesomeIcon.None, false, true, PageColour(p.Page), closed)) {
                    if(closed) c.ClosedSettingsChapters.Remove(last);
                    else c.ClosedSettingsChapters.Add(last);
                    changed = true;
                }
            }
            if(c.ClosedSettingsChapters.Contains(p.Chapter)) continue;
            if(NavItem(p.Label,p.Icon,current == p.Page && search.Length == 0 && !modified,false,PageColour(p.Page))) {
                Navigate(p.Page);
                SearchChanged();
            }
        }
        return changed;
    }

    private static Vector4 PageColour(Page page) => Look.Muted;

    private static bool NavItem(string label, FontAwesomeIcon icon, bool active, bool chapter, Vector4 colour, bool closed = false) {
        var top = ImGui.GetCursorScreenPos();
        var size = new Vector2(ImGui.GetContentRegionAvail().X, Em * (chapter ? 1.8f : 1.9f));
        ImGui.PushID(chapter ? 1 : 0);
        var hit = ImGui.InvisibleButton(label, size);
        ImGui.PopID();
        var over = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();
        if(chapter) {
            draw.AddText(top + new Vector2(0.5f*Em,(size.Y-Em)/2),ImGui.GetColorU32(over ? Look.Soft : Look.Muted),label);
            Look.IconText(draw,top + new Vector2(size.X - Em,size.Y/2),closed ? FontAwesomeIcon.ChevronRight : FontAwesomeIcon.ChevronDown,Look.Muted,0.6f);
            return hit;
        }
        if(active || over) draw.AddRectFilled(top,top + size,ImGui.GetColorU32(active ? over ? Look.AccentOver : Look.Accent : Look.RaisedOver),Look.Corner);
        var ink = active ? Look.OnAccent : Look.Soft;
        Look.IconText(draw,top + new Vector2(1.2f*Em,size.Y/2),icon,active ? Look.OnAccent : Look.Muted,0.85f);
        draw.AddText(top + new Vector2(2.3f*Em,(size.Y-Em)/2),ImGui.GetColorU32(ink),label);
        return hit;
    }

    private static void GroupHeading(string label, Page page) {
        var height = 1.7f * Em;
        ImGui.GetWindowDrawList().AddText(ImGui.GetCursorScreenPos() + new Vector2(0,(height-Em)/2),ImGui.GetColorU32(Look.Muted),label);
        ImGui.Dummy(new Vector2(ImGui.GetContentRegionAvail().X,height));
    }

    private static bool ConfirmReset(string label, out bool cancel) {
        var space = ImGui.GetContentRegionAvail().X - ImGui.GetStyle().ItemSpacing.X;
        var confirm = ToolButton(label,FontAwesomeIcon.Redo,space * 0.58f,Look.Coral);
        ImGui.SameLine();
        cancel = ToolButton("Cancel",FontAwesomeIcon.Times,space * 0.42f,Look.Soft);
        return confirm;
    }

    private bool Content(Settings c) {
        var page = Current;
        var searching = search.Length != 0;
        var results = searching || modified || page == Page.Favorites;
        var changed = false;
        var title = searching ? (modified ? "Modified results" : "Search results") : modified ? "Modified settings" : Info(page).Label;
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(title);
        if(!results && page is not (Page.Dependencies or Page.Diagnostics)) {
            ImGui.SameLine();
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + MathF.Max(0,ImGui.GetContentRegionAvail().X - ImGui.GetFrameHeight()));
            if(IconButton("##resetPage",FontAwesomeIcon.Redo,"Reset section")) resetPage = page;
        }
        if(resetPage == page && !results) {
            ImGui.TextWrapped(page switch {
                Page.Permissions => "Reset default permissions and requests? Individual permissions are kept.",
                _ => "Restore the defaults for this section? Your pairs are kept."
            });
            if(ConfirmReset("Reset section",out var cancel)) {
                ResetPage(page,c);
                resetPage = null;
                changed = true;
            }
            if(cancel) resetPage = null;
        }
        if(page == Page.Hands && !results) ghosts.PictureOffNotice(PluginTip.Text);
        if(page == Page.Permissions && !results) ImGui.TextWrapped("Defaults for players without individual permissions. Deny declines requests silently.");
        FindVisible(page,c);
        if(visible.Count == 0) ImGui.TextDisabled(page == Page.Favorites && !searching && !modified ?
            "Use the star beside a setting to pin it here." : "No matching settings.");
        var alpha = Math.Clamp((float)((ImGui.GetTime() - fadeStart) / 0.14),0,1);
        if(searching && alpha < 1) ImGui.PushStyleVar(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * (0.55f + 0.45f * alpha));
        for(var i=0; i<visible.Count; i++) {
            var o = visible[i];
            var first = i == 0 || o.Group != visible[i-1].Group || o.Page != visible[i-1].Page;
            if(first) {
                ImGui.Spacing();
                GroupHeading(results ? o.Heading : o.Group,o.Page);
            }
            var last = i+1 == visible.Count || o.Group != visible[i+1].Group || o.Page != visible[i+1].Page;
            ImGui.PushID(o.Id);
            changed |= Row(o,c,results,first,last);
            ImGui.PopID();
        }
        if(searching && alpha < 1) ImGui.PopStyleVar();
        if(page == Page.General && !results) FromOriginal();
        return changed;
    }

    private bool taking, took, original;
    private string tookSays = string.Empty;

    /// <summary>The original's settings brought over again: asked once more first, as all of yours go.</summary>
    private void FromOriginal() {
        ImGui.Spacing();
        GroupHeading("Slappy & Grabby", Page.General);
        if(!original) { ImGui.TextDisabled("No Slappy & Grabby settings on this computer."); return; }
        if(taking) {
            ImGui.TextWrapped("Replace your settings here with the ones Slappy & Grabby last saved? Your sync code stays. Pairs get the permissions you gave them there, and missing pairs are added.");
            var space = ImGui.GetContentRegionAvail().X - ImGui.GetStyle().ItemSpacing.X;
            if(ToolButton("Copy settings", FontAwesomeIcon.FileImport, space * .58f, Look.Accent)) { (took, tookSays) = takeOver.Take(); taking = false; }
            ImGui.SameLine();
            ImGui.PushID("take");
            if(ToolButton("Cancel", FontAwesomeIcon.Times, space * .42f, Look.Soft)) taking = false;
            ImGui.PopID();
            return;
        }
        if(ToolButton("Copy settings from Slappy & Grabby", FontAwesomeIcon.FileImport, MathF.Min(24 * Em, ImGui.GetContentRegionAvail().X), Look.Accent)) (taking, tookSays) = (true, string.Empty);
        if(tookSays.Length > 0) ImGui.TextColored(took ? Look.Soft : Look.Coral, tookSays);
    }

    /// <summary>What's listed: the page's own - or, of all of them, what's found, changed or your favorite.</summary>
    private void FindVisible(Page page, Settings c) {
        var searching = search.Length != 0;
        visible.Clear();
        var count = searching ? matches.Count : Catalog.Length;
        for(var k = 0; k < count; k++) {
            var o = searching ? matches[k] : Catalog[k];
            if(!searching && !modified && (page == Page.Favorites ? !c.FavoriteSettings.Contains(o.Id) : page != o.Page)) continue;
            if(!searching && !modified && page != Page.Favorites && o.Shown?.Invoke(c) == false) continue;
            if(modified && !IsModified(o,c)) continue;
            visible.Add(o);
        }
    }

    private void ResetPage(Page page, Settings c) {
        foreach(var option in Catalog) if(option.Page == page) Reset(option,c);
    }

    private bool IsModified(Option o, Settings c) {
        if(o.Read != null) return o.Read(c) != o.Read(SettingsDefaults);
        if(o.Colour != null) return o.Colour(c) != o.Colour(SettingsDefaults);
        if(o.Kind == Control.Jobs) return c.KeybindJobs.Count != 0;
        return false;
    }

    private void Reset(Option o, Settings c) {
        if(o.Read != null) {
            Apply(o,c,o.Read(SettingsDefaults));
            transitions.Remove(o.Id);
        } else if(o.Colour != null) o.Colour(c) = o.Colour(SettingsDefaults);
        else if(o.Kind == Control.Jobs) c.KeybindJobs.Clear();
    }

    private bool Row(Option o, Settings c, bool results, bool first, bool last) {
        var changed = false;
        var editor = o.Kind == Control.Editor;
        var permission = o.Kind is Control.Permission or Control.Touch;
        var disabled = !c.Enabled && o.Page is not (Page.General or Page.Interface or Page.Dependencies or Page.Diagnostics)
            || !c.Enabled && o.Id is "InGpose" or "InDuty";
        var reason = disabled ? "Enable the plugin in General." : o.Requires?.Invoke(c);
        var top = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var frame = ImGui.GetFrameHeight();
        var pad = Em * 0.48f;
        var controlWidth = o.Kind switch {
            Control.Toggle or Control.Colour => ToggleWidth,
            Control.Editor => frame,
            _ => MathF.Min(12.5f * Em, width - 2*pad)
        };
        var stacked = width - controlWidth < 16 * Em;
        var textWidth = MathF.Max(4 * Em,width - (stacked ? 0 : controlWidth + pad) - 2 * frame - 2 * pad);
        var textLeft = top.X + pad + frame;
        if(permission) textWidth -= Em * 1.4f;
        var title = ImGui.CalcTextSize(o.Title,false,textWidth);
        var subtitle = reason ?? o.Description;
        var lines = subtitle.Length == 0 ? 0 : ImGui.CalcTextSize(subtitle,false,textWidth).Y + 3 * Scale;
        var warning = o.Warning.Length == 0 ? 0 : ImGui.CalcTextSize(o.Warning,false,textWidth - Em * 1.3f).Y + 4 * Scale;
        var body = MathF.Max(frame,title.Y + lines + warning);
        var height = 2*pad + body + (stacked ? frame + pad : 0);
        var end = top + new Vector2(width,height);
        if(!editor && !ImGui.IsRectVisible(top,end) && !ImGui.IsAnyItemActive()) {
            ImGui.Dummy(new Vector2(width,height));
            if(!last) ImGui.SetCursorScreenPos(new Vector2(top.X,end.Y));
            return false;
        }
        // Keep the hover-only reset button submitted until its click is released.
        var over = ImGui.IsWindowHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem) && ImGui.IsMouseHoveringRect(top,end);
        var draw = ImGui.GetWindowDrawList();
        var fill = over ? Vector4.Lerp(Look.Raised,Look.RaisedOver,0.45f) : Look.Raised with { W = 0.75f };
        var corners = first && last ? ImDrawFlags.None : first ? ImDrawFlags.RoundCornersTop :
            last ? ImDrawFlags.RoundCornersBottom : ImDrawFlags.RoundCornersNone;
        draw.AddRectFilled(top,end,ImGui.GetColorU32(fill),Look.Corner,corners);
        if(!first) draw.AddLine(top + new Vector2(pad,0), new Vector2(end.X-pad,top.Y), ImGui.GetColorU32(ImGuiCol.Separator));
        var star = c.FavoriteSettings.Contains(o.Id);
        ImGui.SetCursorScreenPos(top + new Vector2(0,pad));
        if((star || over) && IconButton("##pin", FontAwesomeIcon.Star, star ? "Remove from favorites" : "Add to favorites",star)) {
            if(star) c.FavoriteSettings.Remove(o.Id);
            else c.FavoriteSettings.Add(o.Id);
            changed = true;
        }
        var textAt = new Vector2(textLeft,top.Y + pad + MathF.Max(0,(body-title.Y-lines-warning)/2));
        if(permission) {
            Look.IconText(draw,textAt+new Vector2(Em/2,Em/2),PermissionIcon(o.Id),PageColour(o.Page),0.9f);
            textAt.X += Em * 1.4f;
        }
        ImGui.SetCursorScreenPos(textAt);
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX()+textWidth);
        ImGui.TextUnformatted(o.Title);
        if(lines > 0) {
            ImGui.SetCursorScreenPos(textAt + new Vector2(0,title.Y + 3*Scale));
            ImGui.TextColored(Secondary,subtitle);
        }
        if(warning > 0) {
            var at = textAt + new Vector2(0,title.Y + lines + 4*Scale);
            Look.IconText(draw,at + new Vector2(Em/2,Em/2),FontAwesomeIcon.ExclamationTriangle,TextColour,0.85f);
            ImGui.SetCursorScreenPos(at + new Vector2(Em * 1.3f,0));
            ImGui.TextUnformatted(o.Warning);
        }
        ImGui.PopTextWrapPos();
        var controlAt = new Vector2(end.X - pad - controlWidth, stacked ? end.Y - pad - frame : top.Y + pad + (body-frame)/2);
        var resetAt = stacked ? new Vector2(end.X - frame - pad,top.Y + pad) : controlAt - new Vector2(frame,0);
        if(over && reason == null && IsModified(o,c)) {
            ImGui.SetCursorScreenPos(resetAt);
            if(IconButton("##back",FontAwesomeIcon.Redo,"Restore default")) {
                if(editor) pendingReset = o.Id;
                else { Reset(o,c); changed = true; }
            }
        }
        var open = editor && (!results || expanded.Contains(o.Id));
        ImGui.SetCursorScreenPos(controlAt);
        ImGui.BeginDisabled(reason != null);
        if(!editor) changed |= ControlFor(o,c,controlWidth);
        else if(results) {
            var expand = IconButton("##expand", open ? FontAwesomeIcon.ChevronUp : FontAwesomeIcon.ChevronDown, open ? "Close editor" : "Edit here");
            ImGui.SetCursorScreenPos(new Vector2(textLeft,top.Y));
            expand |= ImGui.InvisibleButton("##editorLabel",new Vector2(MathF.Max(1,resetAt.X - textLeft),height));
            if(expand) {
                if(open) expanded.Remove(o.Id); else expanded.Add(o.Id);
                open = !open;
            }
        }
        ImGui.EndDisabled();
        if(over && ImGui.GetMousePos().X >= textLeft && ImGui.GetMousePos().X < resetAt.X) {
            if(reason != null) PluginTip.Text(reason);
            else if(o.Tip.Length > 0) PluginTip.Text(o.Tip);
        }
        ImGui.SetCursorScreenPos(top);
        ImGui.Dummy(new Vector2(width,height));
        if(!last) ImGui.SetCursorScreenPos(new Vector2(top.X,end.Y));
        if(pendingReset == o.Id) {
            ImGui.TextWrapped("Restore the defaults for this group?");
            if(ConfirmReset("Restore",out var cancel)) { Reset(o,c); changed = true; pendingReset = null; }
            if(cancel) pendingReset = null;
        }
        if(open && reason == null) {
            changed |= Editor(o,c);
        }
        return changed;
    }

    private bool Editor(Option o, Settings c) {
        switch(o.Id) {
            case "Dependencies":
                Dependencies();
                return false;
            case "SupportLog":
                Support(c);
                return false;
        }
        return false;
    }
}
