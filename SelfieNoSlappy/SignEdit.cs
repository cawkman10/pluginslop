using System;
using System.Numerics;
using System.Text.Json;
using Dalamud.Bindings.ImGui;

namespace PhoneSelfie;

// Hand sign edit mode: two handles on each raised sign hand. The hand's - drag it with the left button to move the hand,
// hold the right button and drag to turn it (Shift: roll), the wheel over it to bring it nearer or further. The elbow's -
// drag it to swing the elbow round (the arm's way to the hand). Ctrl held: the other hand gets the same, mirrored.
// Kept per sign and per hand (Settings.SignEdits), on top of the sign's own place and its animation: a move (arm lengths),
// a turn round the wrist - and, on ones made before the arm went by itself (HandPlaceArm.cs), the elbow's pull -, all in the body's frame. Pairs are sent the one for the sign that's up ("hsga").
internal readonly record struct SignEditData(Vector3 Move, Quaternion Turn, Vector3 Elbow, float Swing = 0) {   // (Swing: the elbow's, ElbowHandle.cs)
    public static readonly SignEditData None = new(Vector3.Zero, Quaternion.Identity, Vector3.Zero);
    public bool Nothing => Move == Vector3.Zero && Swing == 0 && Elbow.LengthSquared() < 1e-8f && Turn.X * Turn.X + Turn.Y * Turn.Y + Turn.Z * Turn.Z < 1e-10f;
}
