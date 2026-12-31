using System.Numerics;
using Dalamud.Interface.Utility;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.Graphics.Kernel;

namespace GrabbySlappy;

// use the same camera and viewport as Dalamud, sampled once for a batch of points
internal readonly record struct ScreenProjection(Matrix4x4 Matrix, Vector2 Origin, Vector2 HalfSize) {
    public static unsafe bool TryGet(out ScreenProjection projection) {
        projection = default;
        var control = Control.Instance();
        var device = Device.Instance();
        if(control == null || device == null || device->Width == 0 || device->Height == 0) return false;
        projection = new ScreenProjection(control->ViewProjectionMatrix, ImGuiHelpers.MainViewport.Pos,
            new Vector2(device->Width, device->Height) * 0.5f);
        return true;
    }
}
