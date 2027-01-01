using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

/// <summary>Whom you carry: how, and putting them down. Carried yourself: who by, and getting down.</summary>
internal sealed class CarryWindow(Carrying carrying) : ZoomWindow("Carrying###PrimProperCarry", ImGuiWindowFlags.AlwaysAutoResize, whole: true) {
    protected override void DrawBody() {
        var wide = MathF.Max(280 * UiScale, ImGui.GetFontSize() * 19f);
        if(carrying.CarriedBy != 0) {
            ImGui.TextUnformatted($"{carrying.CarrierName} is carrying you");
            if(carrying.CarriedKind is >= 0 and var kind) ImGui.TextDisabled(CarryData.Names[kind]);
            if(Look.ToolButton("Get down", FontAwesomeIcon.ArrowDown, wide, Look.Coral)) carrying.GetDown();
        }
        Carrying.CarryOne? down = null;
        foreach(var one in carrying.Ones) {
            ImGui.PushID(one.Slot);
            ImGui.TextUnformatted(one.Name);
            ImGui.SameLine();
            if(!one.On) ImGui.TextDisabled("asked, no answer yet");
            else ImGui.NewLine();
            var high = ImGui.GetFrameHeight();
            ImGui.SetNextItemWidth(wide - high - ImGui.GetStyle().ItemInnerSpacing.X);
            if(ImGui.BeginCombo("##way", CarryData.Names[one.Kind])) {
                foreach(var kind in CarryData.Order) if(ImGui.Selectable($"{CarryData.Names[kind]}##{kind}", kind == one.Kind)) carrying.Set(one, kind);
                ImGui.EndCombo();
            }
            if(ImGui.IsItemHovered()) PluginTip.Text("How you carry them. /slappy cpose goes to the next one.");
            ImGui.SameLine(0, ImGui.GetStyle().ItemInnerSpacing.X);
            if(Look.ActionButton("##down", FontAwesomeIcon.Times, null, new Vector2(high), false, Look.Coral, Look.Stop)) down = one;
            if(ImGui.IsItemHovered()) PluginTip.Text($"Put {one.Name} down");
            ImGui.PopID();
        }
        if(down != null) carrying.Stop(down, "put down.");
        if(carrying.Ones.Count > 1 && Look.ToolButton("Put everyone down", FontAwesomeIcon.Stop, wide, Look.Coral)) carrying.StopAll("everyone put down.");
        if(carrying.Ones.Count is > 0 and < Carrying.Most) ImGui.TextDisabled("Target someone else and use Carry again to hold them too.");
    }
}
