using System.Numerics;

namespace Ape;

/// <summary>Centres and radii interpolate linearly. All coordinates and lengths are common-space metres.</summary>
public readonly record struct Sweep(Vector3 A, Vector3 B, float RadiusA, float RadiusB) {
}
