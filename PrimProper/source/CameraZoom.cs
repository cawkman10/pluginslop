using System;
using Camera = FFXIVClientStructs.FFXIV.Client.Game.Camera;

namespace GrabbySlappy;

// Ctrl over one on your leash (their body - or the breasts, a nipple chain): the wheel's the leash's, so the camera
// can't zoom at all meanwhile - its nearest and furthest set to where it is now (put back after). Putting the zoom
// back after the game had moved it still let it jump now and then.
/// <summary>The camera's zoom while the wheel is for something else: held still, or put back after a turn of the wheel.</summary>
/// <param name="phoneHas">The phone has the camera: left alone - each puts back only its own.</param>
/// <param name="time">Seconds.</param>
internal sealed unsafe class CameraZoom() {
    // held still
    private nint on;                                  // (the camera it's held on. 0: none)
    private float least, most;
    private (float Least, float Most, float Held)? fov;   // (null: it can't be told)

    /// <summary>Not held any more: its limits as they were.</summary>
    internal void LetGo() {
        if(on == 0) return;
        // (the camera it was held on, put back as it was - another one in front since (GPose, a cutscene): that one still.
        // They're the camera manager's own and none has been seen to go, but nothing says so: one it hasn't got now is left alone)
        var was = on;
        on = 0;
        if(!GameCamera.IsOne(was)) return;
        var camera = (Camera*)was;
        camera->MinDistance = least; camera->MaxDistance = most;
        if(fov is { } view && GameCamera.FovThere(camera)) { CamFov(camera, 1) = view.Least; CamFov(camera, 2) = view.Most; }
    }
}
