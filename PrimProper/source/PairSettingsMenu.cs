using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

internal static partial class Look {
    internal static FontAwesomeIcon PermissionIcon(string name) => name switch {
        "Pair Emotes" => FontAwesomeIcon.UserFriends,
        "Touch" => FontAwesomeIcon.HandPaper,
        "Hands" or "Hold hands" => FontAwesomeIcon.HandHoldingHeart,
        "Carry" => FontAwesomeIcon.PeopleCarry,
        "Thrown items" or "Throws" => FontAwesomeIcon.BaseballBall,
        _ => FontAwesomeIcon.UserShield,
    };

    internal static void ThrowsTip() {
        if(ImGui.IsItemHovered()) PluginTip.Text("Thrown items.\nOn: what they throw can hit you.\nOff: it goes past you. They aren't asked or told.");
    }

    internal static void PermissionTip(string name) { if(name == "Touch") TouchTip(); else if(name == "Carry") CarryTip(); else if(name == "Hold hands") HandsTip(); else ThrowsTip(); }
    internal static void HandsTip() { if(ImGui.IsItemHovered()) PluginTip.Text("Hold hands.\nOn: they can take your hand and walk with you without asking.\nOff: you're asked each time."); }
    internal static void CarryTip() { if(ImGui.IsItemHovered()) PluginTip.Text("Carry.\nOn: they can pick you up without asking.\nOff: you're asked each time."); }

    internal static void TouchTip() {
        if(ImGui.IsItemHovered()) PluginTip.Text("Touch.\nOn: they can put a hand on you or slap you. Never the bust or the pelvis, whatever plugin they have.\nOff: their hands don't land on you.");
    }

    internal static bool PermissionCheck(string label, FontAwesomeIcon icon, ref bool value) {
        var at = ImGui.GetCursorScreenPos();
        var height = ImGui.GetFrameHeight();
        var gap = ImGui.GetStyle().ItemInnerSpacing;
        ImGui.PushStyleVar(ImGuiStyleVar.ItemInnerSpacing, new Vector2(height + 2 * gap.X, gap.Y));
        var changed = UiToggle(label, ref value);
        ImGui.PopStyleVar();
        var center = at + new Vector2(ToggleWidth + height / 2 + gap.X, height / 2);
        IconText(ImGui.GetWindowDrawList(), center, icon, ImGui.GetStyle().Colors[(int)ImGuiCol.Text], 0.85f);
        return changed;
    }
}

/// <summary>Draws the cog popup menu for toggling a pair's permissions, the emote policy, and unpair actions.</summary>
internal sealed class PairSettingsMenu(Settings config, PairList pairList, PairSounds pairSounds, Consents consents,
    PairSettingsMenu.PolicySwitch emoteSwitch) {
    internal delegate bool PolicySwitch(ref Settings.EmotePolicy value, float width);

    internal bool PairEmoteOverride(ref Settings.EmotePolicy? policy, float width) {
        ImGui.TextDisabled(policy.HasValue ? "Pair Emotes" : "Pair Emotes (default)");
        var value = policy ?? config.PairEmotes;
        var changed = emoteSwitch(ref value, width);
        if(changed) policy = value;
        var reset = ImGui.IsItemClicked(ImGuiMouseButton.Right);
        if(ImGui.IsItemHovered()) PluginTip.Show("Pair Emotes", "Only applies to invitations from this player.",
            ("Set permission", "LMB"), ("Use default", "RMB"));
        if(!reset || !policy.HasValue) return changed;
        policy = null;
        return true;
    }

    internal bool Draw(string key, SyncPair? direct, out bool remove, string autoName = "", bool configured = false) {
        remove = false;
        if(Look.PairButton("settings", FontAwesomeIcon.Cog, ImGui.IsPopupOpen("##pairsettings") ? Look.Sky : null)) ImGui.OpenPopup("##pairsettings");
        if(ImGui.IsItemHovered()) PluginTip.Action("Open pair settings");
        if(!PluginTip.BeginPopup("##pairsettings")) return false;

        var pref = direct == null ? pairList.AutoPrefShown(key) : null;
        var choices = consents.ReadChoices(direct, pref);
        var height = ImGui.GetFrameHeight();
        var textOffset = height + ImGui.GetStyle().ItemInnerSpacing.X;
        const string resetLabel = "Reset to defaults";
        var width = textOffset + MathF.Max(ImGui.CalcTextSize("Disable Thrown items").X,
            ImGui.CalcTextSize(resetLabel).X) + ImGui.GetStyle().FramePadding.X;
        var removal = direct != null ? "Unpair Permanently" : configured ? "Forget Settings" : null;
        const string shortcut = "Ctrl + LMB";
        var padding = ImGui.GetStyle().FramePadding;
        var badgeWidth = PluginTip.BadgeWidth(shortcut, padding);
        if(removal != null)
            width = MathF.Max(width, textOffset + ImGui.CalcTextSize(removal).X + height + badgeWidth);
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, Look.RaisedOver);
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, Look.RaisedHeld);
        ImGui.TextDisabled("Permissions");
        var changed = Toggle("Touch", ref choices.Touch);
        changed |= Toggle("Hold hands", ref choices.Hands);
        changed |= Toggle("Carry", ref choices.Carry);
        changed |= Toggle("Thrown items", ref choices.Throws);
        ImGui.Separator();
        changed |= PairEmoteOverride(ref choices.PairEmotes, width);
        ImGui.Separator();
        var reset = Row("reset", FontAwesomeIcon.Undo, resetLabel);
        if(ImGui.IsItemHovered()) PluginTip.Action("Restore default permissions and sound");
        if(removal != null) {
            ImGui.Separator();
            var at = ImGui.GetCursorScreenPos();
            var clicked = Row("remove", FontAwesomeIcon.Trash, removal, danger: true);
            PluginTip.Badge(shortcut, at + new Vector2(width - badgeWidth, 0), padding, height, ImGui.GetIO().KeyCtrl);
            if(ImGui.IsItemHovered())
                PluginTip.Show(null, direct != null ? "You will need to exchange codes again."
                    : "Clear saved permissions, mute and pause for this auto-pair.", (removal, shortcut));
            if(clicked && ImGui.GetIO().KeyCtrl && ImGui.IsMouseReleased(ImGuiMouseButton.Left)) {
                remove = true;
                ImGui.CloseCurrentPopup();
            }
        }
        ImGui.PopStyleColor(2);
        PluginTip.EndPopup();

        if(reset) {
            choices = consents.ReadChoices(null, null);
            pairSounds.SetOverride(key, null);
            if(direct != null && pairSounds.DirectMuted) pairSounds.Stop(key);
        }
        if(!changed && !reset) return false;
        if(direct != null || pref != null || !reset) consents.SetPermissions(direct, key, autoName, choices);
        return true;

        bool Toggle(string name, ref bool enabled) {
            var clicked = Row(name, Look.PermissionIcon(name), (enabled ? "Disable " : "Enable ") + name, enabled);
            if(clicked) enabled = !enabled;
            Look.PermissionTip(name);
            return clicked;
        }

        bool Row(string id, FontAwesomeIcon icon, string label, bool strike = false, bool danger = false) {
            var at = ImGui.GetCursorScreenPos();
            var clicked = ImGui.Selectable("##" + id, false, ImGuiSelectableFlags.DontClosePopups, new Vector2(width, height));
            var draw = ImGui.GetWindowDrawList();
            var color = danger ? Look.Bad : ImGui.GetStyle().Colors[(int)ImGuiCol.Text];
            var center = at + new Vector2(height / 2);
            Look.IconText(draw, center, icon, color, 0.85f);
            if(strike) {
                var slash = new Vector2(height * 0.33f, height * 0.29f);
                draw.AddLine(center - slash, center + slash, ImGui.GetColorU32(ImGuiCol.PopupBg), height * 0.17f);
                draw.AddLine(center - slash, center + slash, ImGui.GetColorU32(color), height * 0.08f);
            }
            draw.AddText(at + new Vector2(textOffset, (height - ImGui.GetTextLineHeight()) / 2),
                ImGui.GetColorU32(color), label);
            return clicked;
        }
    }
}
