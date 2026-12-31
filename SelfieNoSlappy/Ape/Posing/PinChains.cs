using System.Collections.Immutable;

namespace Ape.Posing;

/// <summary>
/// Which bones a pin bends to hold its bone, from the skeleton; resolved when the solve runs,
/// never stored. Nothing at or above the body (<see cref="Body"/>) ever turns: that would move the
/// whole character. Pure.
/// </summary>
public static class PinChains
{
    public const string HandL = "j_te_l", HandR = "j_te_r", Body = "n_hara", Hips = "j_kosi", Head = "j_kao";

    /// <summary>Whether <paramref name="bone"/> hangs below <paramref name="above"/>.</summary>
    public static bool IsBelow(PoseRig skeleton, int bone, int above)
    {
        for (var b = (int)skeleton.Bones[bone].Parent; b >= 0; b = skeleton.Bones[b].Parent)
            if (b == above)
                return true;
        return false;
    }
}
