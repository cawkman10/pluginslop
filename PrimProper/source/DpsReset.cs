using System;
using System.Collections;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

internal static class DpsReset {
    internal static readonly Settings SettingsDefaults = new() { DefThrows = true, DefFluids = true };
    private static readonly Dictionary<(Type, string), FieldInfo?> resetFieldCache = new();

    internal static FieldInfo? ResetField(Type type, string name) {
        if(!resetFieldCache.TryGetValue((type, name), out var field))
            resetFieldCache[(type, name)] = field = type.GetField(name, BindingFlags.Public | BindingFlags.Instance);
        return field;
    }

    /// <summary>"Name" or "Name[3]": that field (or that one of it) on <paramref name="owner"/> - false: no such thing.</summary>
    internal static bool ResetRead(object owner, string spec, out object? value) {
        value = null;
        var at = spec.IndexOf('[');
        var field = ResetField(owner.GetType(), at < 0 ? spec : spec[..at]);
        if(field == null) return false;
        var whole = field.GetValue(owner);
        if(at < 0) { value = whole; return true; }
        var index = int.Parse(spec[(at + 1)..^1]);
        var elementType = field.FieldType.IsArray ? field.FieldType.GetElementType()! : typeof(object);
        if(whole is Array array && index < array.Length) { value = array.GetValue(index); return true; }
        value = elementType.IsValueType ? Activator.CreateInstance(elementType) : null;   // (no such one: as it comes, nothing)
        return true;
    }

    internal static bool ResetSame(object? a, object? b) {
        if(a is Array x && b is Array y) {
            if(x.Length != y.Length) return false;
            for(var i = 0; i < x.Length; i++) if(!Equals(x.GetValue(i), y.GetValue(i))) return false;
            return true;
        }
        return Equals(a, b);
    }

    internal static bool ResetIsDefault(object owner, object defaults, string spec) =>
        !ResetRead(owner, spec, out var now) || !ResetRead(defaults, spec, out var was) || ResetSame(now, was);

    /// <summary>Puts one back as it comes (an array: a copy of the one it comes with; an object of settings: a new one).</summary>
    internal static void ResetPut(object owner, object defaults, string spec) {
        if(!ResetRead(defaults, spec, out var was)) return;
        var at = spec.IndexOf('[');
        var field = ResetField(owner.GetType(), at < 0 ? spec : spec[..at]);
        if(field == null) return;
        if(at < 0) {
            object? copy = was switch {
                Array array => array.Clone(),
                null => null,
                _ when was.GetType().IsValueType || was is string => was,
                _ => Activator.CreateInstance(was.GetType()),
            };
            if(copy is Array items && items.GetType().GetElementType() is { IsValueType: false, IsArray: false } kind && kind != typeof(string))
                for(var i = 0; i < items.Length; i++) items.SetValue(Activator.CreateInstance(kind), i);   // (settings objects in it: new ones)
            field.SetValue(owner, copy);
            return;
        }
        var index = int.Parse(spec[(at + 1)..^1]);
        if(field.GetValue(owner) is Array mine && index < mine.Length) mine.SetValue(was, index);
    }

    /// <summary>The reload arrow after the last item: dim as it comes, lit when changed, pink under the mouse - clicked,
    /// these of <paramref name="of"/>'s back to as they come. True: put back.</summary>
    internal static bool ResetIcon(Settings of, params string[] specs) => ResetIconOf(of, SettingsDefaults, specs);

    internal static bool ResetIconOf(object owner, object defaults, params string[] specs) {
        var same = true;
        foreach(var spec in specs) if(!ResetIsDefault(owner, defaults, spec)) { same = false; break; }
        if(!ResetArrow("##rst" + string.Join(",", specs), same)) return false;
        foreach(var spec in specs) ResetPut(owner, defaults, spec);
        return true;
    }

    private static bool ResetArrow(string id, bool same) {
        ImGui.SameLine(0, 4 * UiScale);
        var height = ImGui.GetFrameHeight();
        var size = new Vector2(height * 0.8f, height);
        var at = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton(id, size);
        var hovered = ImGui.IsItemHovered();
        var alpha = ImGui.GetStyle().Alpha;   // (in a part that's off: faded with it)
        var colour = hovered ? Look.PanelAccent : ImGui.GetStyle().Colors[(int)(same ? ImGuiCol.TextDisabled : ImGuiCol.Text)];
        colour.W *= alpha;
        if(same) return false;   // (as it comes: nothing to put back)
        Look.IconText(ImGui.GetWindowDrawList(), at + size / 2, FontAwesomeIcon.Redo, colour, 0.8f);
        if(hovered) PluginTip.Action("Restore default");
        return clicked;
    }
}
