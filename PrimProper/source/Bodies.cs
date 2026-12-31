using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;
using GameCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace GrabbySlappy;

internal static partial class BodyKind {
    private static Func<IGameObject?> actingBody = null!;
    private static Func<nint, bool> passedOut = null!;

    internal static void UseBodyGuards(Func<IGameObject?> acting, Func<nint, bool> outCold) => (actingBody, passedOut) = (acting, outCold);

    // Lalafell are left out (they look like children) - as they're drawn: a Lalafell made another race with
    // Glamourer / Mare is drawn as that race (allowed); anyone made a Lalafell that way is drawn as one (left out).
    // Children of any race (NPCs, or anyone drawn with a child's body) are left out just the same: wherever a Lalafell's
    // spoken of here or asked about with these, a child is one too.

    /// <summary>Lalafell (as they're drawn) - or you one: grabs, slaps and hand holding, yes; but nothing of the breasts,
    /// butt, thighs, penis or balls, or the skin round the hips.</summary>
    internal static bool LalaGuard(nint actor) => LalaOnly(actor) || passedOut(actor);
    /// <summary>...a Lalafell only, passed out or not: how an arm's placed doesn't change because somebody passes out, nor what they've put over their name.</summary>
    internal static bool LalaOnly(nint actor) => SelfLalafell || DrawnLalafell(actor) || ActingLalafell;
    /// <summary>...or the one whose hands the mouse has instead of yours (Actor Hands; GPose: your target there).</summary>
    private static bool ActingLalafell => actingBody() is { } acting && DrawnLalafell(acting.Address);
    internal static bool LalaOff(ZoneKind kind) => kind is ZoneKind.Butt or ZoneKind.Breasts or ZoneKind.Thighs or ZoneKind.Penis or ZoneKind.Balls;
}

/// <summary>
/// The spring on one bone: a location offset, a rotation offset (axis * angle) and a scale (bulge), each pulled back
/// to its target (nothing, or where a grab holds it) and slowed by damping - so a let-go or a slap wobbles and settles.
/// Everything is in the character's model space.
/// </summary>
public sealed class BoneSpring {
    public Vector3 OffsetTarget { get; private set; }
    public Vector3 TurnTarget { get; private set; }
    public float BulgeTarget { get; private set; }
    public bool Held { get; private set; }

    internal void LetGo(bool squeezeOnly = false) {
        Held = false;
        if(!squeezeOnly) OffsetTarget = TurnTarget = Vector3.Zero;
        BulgeTarget = 0;
    }
}
