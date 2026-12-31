using System;
using System.Numerics;

namespace GrabbySlappy;

// Hands resting on the skin: hand shapes for each area of the body, from the example poses (a character on herself;
// another hugging her from behind). Each one: the fingers' way in the body's frame (X its left, Y up, Z forward) for
// the area on the body's LEFT side (mirrored for the right), and every finger joint's turn against the hand - for the
// left hand and the right one - set exactly as posed (then each finger curls onto the skin from there).
internal sealed record TouchPreset(string Name, Vector3 Dir, (string Joint, Quaternion K)[] Left, (string Joint, Quaternion K)[] Right);
