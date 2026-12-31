using System;
using System.Numerics;
using Ape.Posing;

namespace GrabbySlappy;

/// <summary>Body part and skin surface categories for grabs, slaps, springs, and hand holds.</summary>
public enum ZoneKind { Butt, Breasts, Belly, Thighs, Penis, Balls, Body, Skin, Hand, Ears, Tail, Hair }
// Body: the torso's skin (for the arm not to go through it; touchable too). Skin: the rest of the body's skin (arms, legs,
// neck...) - a hand can rest anywhere on it, it just doesn't pull anything.

/// <summary>
/// One grabbable part: which bone moves, where its circle sits and how it springs.
/// Numbers follow the Physics Bones Guide (butt slides + tilts, breasts swing, belly bulges, thighs spin).
/// </summary>
public sealed record ZoneDef(
    string Name, ZoneKind Kind, string Bone,
    float Radius,          // circle radius, metres on a normal-sized character
    float Frequency,       // bounce speed, Hz
    float Damping,         // 0 = bounces forever, 1 = no bounce
    float MaxPull,         // how far a grab can drag the bone, metres
    float MaxAngle,        // how far it can tilt / spin, degrees
    float MoveShare,       // how much of a grab moves the bone (location)
    float TiltShare,       // how much of a grab tilts it (rotation)
    float SlapKick,        // slap push, m/s
    float SlapSpin,        // slap spin, degrees
    float SlapBulge,       // slap squash / bulge (scale)
    float Squeeze,         // squash while held (scale)
    string[] Carry,        // child bones that go along with it (so whatever the body is weighted to moves)
    bool Twist = false,    // true: turns round itself (thigh, spine); false: slides and tilts (soft bones)
    string[][]? Chains = null,   // bone chains, base to tip, that bend along their length like a snake (the penis)
    float PullLimit = 1f,        // this part's own share of the pull limit (how far a grab can take it)
    float FingerAngle = 0f) {    // grabbing with a hand: where the fingers point, degrees round the part from its "up"
                                 // (0 = up the body, 90 = toward the body's middle, 180 = down)

    /// <summary>The soft bones in a thigh: the back one (iv_daitai_phys, with the copies clothing uses) and the front
    /// one (ya_daitai_phys). Whichever the body is weighted to moves.</summary>
    private static string[] ThighFlesh(string side) => new[] {
        $"iv_daitai_phys_{side}", $"nf_iv_daitai_phys_{side}", $"nf_pnty_nf_iv_daitai_phys_{side}", $"nf_pant_nf_iv_daitai_phys_{side}",
        $"ya_daitai_phys_{side}" };

    public static readonly ZoneDef[] All = {
        new("Left cheek", ZoneKind.Butt, "iv_shiri_l", 0.10f, 2.4f, 0.22f, 0.10f, 14f, 1.0f, 0.55f, 1.5f, 10f, 0.07f, 0.04f, new[] { "ya_shiri_phys_l" }, FingerAngle: 180f),
        new("Right cheek", ZoneKind.Butt, "iv_shiri_r", 0.10f, 2.4f, 0.22f, 0.10f, 14f, 1.0f, 0.55f, 1.5f, 10f, 0.07f, 0.04f, new[] { "ya_shiri_phys_r" }, FingerAngle: 180f),
        new("Left breast", ZoneKind.Breasts, "j_mune_l", 0.085f, 1.9f, 0.2f, 0.07f, 30f, 0.45f, 1.0f, 1.1f, 8f, 0.05f, 0.03f, new[] { "iv_c_mune_l", "iv_kyokin_phys_l" }, PullLimit: 0.5f, FingerAngle: 0f),
        new("Right breast", ZoneKind.Breasts, "j_mune_r", 0.085f, 1.9f, 0.2f, 0.07f, 30f, 0.45f, 1.0f, 1.1f, 8f, 0.05f, 0.03f, new[] { "iv_c_mune_r", "iv_kyokin_phys_r" }, PullLimit: 0.5f, FingerAngle: 0f),
        // belly: a small twist round the spine, a touch of scale, almost no sliding
        new("Belly", ZoneKind.Belly, "j_sebo_a", 0.12f, 2.6f, 0.3f, 0.006f, 5f, 0.08f, 1.0f, 0.1f, 3f, 0.025f, 0.01f,
            new[] { "iv_fukubu_phys", "iv_fukubu_phys_l", "iv_fukubu_phys_r" }, true, FingerAngle: 90f),
        // thighs: mostly a twist round the thigh itself, a little scale jiggle, barely any sliding
        new("Left thigh", ZoneKind.Thighs, "j_asi_a_l", 0.09f, 3.5f, 0.25f, 0.012f, 18f, 0.12f, 1.0f, 0.2f, 14f, 0.05f, 0.02f, ThighFlesh("l"), true, PullLimit: 0.3f, FingerAngle: 180f),
        new("Right thigh", ZoneKind.Thighs, "j_asi_a_r", 0.09f, 3.5f, 0.25f, 0.012f, 18f, 0.12f, 1.0f, 0.2f, 14f, 0.05f, 0.02f, ThighFlesh("r"), true, PullLimit: 0.3f, FingerAngle: 180f),
        // penis: the erect chain and the flaccid one bend together (only one of them shows at a time); no sliding,
        // a grab or slap swings the whole length and the tip follows behind the base
        new("Penis", ZoneKind.Penis, "iv_ochinko_a", 0.05f, 2.6f, 0.22f, 0f, 75f, 0f, 0.8f, 0f, 30f, 0f, 0f, Array.Empty<string>(),
            Chains: new[] {
                new[] { "iv_ochinko_a", "iv_ochinko_b", "iv_ochinko_c", "iv_ochinko_d", "iv_ochinko_e", "iv_ochinko_f" },
                new[] { "iv_funyachin_phy_a", "iv_funyachin_phy_b", "iv_funyachin_phy_c", "iv_funyachin_phy_d" } }, FingerAngle: 90f),
        // balls: left and right each slide, swing and squish (with the copies clothing uses)
        new("Left ball", ZoneKind.Balls, "iv_kintama_phys_l", 0.045f, 1.43f, 0.18f, 0.04f, 12f, 1.0f, 0.4f, 1.2f, 8f, 0.06f, 0.05f,
            new[] { "iv_kougan_l", "nf_iv_kintama_phys_l", "nf_pnty_nf_iv_kintama_phys_l", "nf_pant_nf_iv_kintama_phys_l" }, PullLimit: 0.4f, FingerAngle: 0f),
        new("Right ball", ZoneKind.Balls, "iv_kintama_phys_r", 0.045f, 1.43f, 0.18f, 0.04f, 12f, 1.0f, 0.4f, 1.2f, 8f, 0.06f, 0.05f,
            new[] { "iv_kougan_r", "nf_iv_kintama_phys_r", "nf_pnty_nf_iv_kintama_phys_r", "nf_pant_nf_iv_kintama_phys_r" }, PullLimit: 0.4f, FingerAngle: 0f),
        // anywhere else on the body: a hand rests on it (where you click), nothing is pulled. Last, so the others keep
        // their numbers (sync sends them)
        new("Skin", ZoneKind.Skin, "j_kosi", 0.05f, 1f, 1f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, Array.Empty<string>(), FingerAngle: 180f),
        // someone's hand: hand holding (both hands meet - their arm moves too)
        new("Hand L", ZoneKind.Hand, "j_te_l", 0.05f, 1f, 1f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, Array.Empty<string>(), FingerAngle: 0f),
        new("Hand R", ZoneKind.Hand, "j_te_r", 0.05f, 1f, 1f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, Array.Empty<string>(), FingerAngle: 0f),
        // ears and the tail: pulled, they turn (bend along their bones, the tip trailing) and spring back. (This spring is
        // just the pull - calm; the links' own swing on top of it is in LooseChains.) Every race's
        // ear bones are listed - a skeleton only has some (j_mimi: most; j_zera..j_zerd: Viera's long ears)
        new("Left ear", ZoneKind.Ears, "j_mimi_l", 0.035f, 3.0f, 0.35f, 0f, 90f, 0f, 1.0f, 0f, 25f, 0f, 0f, Array.Empty<string>(),
            Chains: new[] { new[] { "j_zera_a_l", "j_zera_b_l" }, new[] { "j_zerb_a_l", "j_zerb_b_l" }, new[] { "j_zerc_a_l", "j_zerc_b_l" },
                new[] { "j_zerd_a_l", "j_zerd_b_l" }, new[] { "j_mimi_l" } }),
        new("Right ear", ZoneKind.Ears, "j_mimi_r", 0.035f, 3.0f, 0.35f, 0f, 90f, 0f, 1.0f, 0f, 25f, 0f, 0f, Array.Empty<string>(),
            Chains: new[] { new[] { "j_zera_a_r", "j_zera_b_r" }, new[] { "j_zerb_a_r", "j_zerb_b_r" }, new[] { "j_zerc_a_r", "j_zerc_b_r" },
                new[] { "j_zerd_a_r", "j_zerd_b_r" }, new[] { "j_mimi_r" } }),
        new("Tail", ZoneKind.Tail, "n_sippo_a", 0.04f, 1.8f, 0.45f, 0f, 240f, 0f, 1.0f, 0f, 35f, 0f, 0f, Array.Empty<string>(),
            Chains: new[] { new[] { "n_sippo_a", "n_sippo_b", "n_sippo_c", "n_sippo_d", "n_sippo_e" },
                new[] { "j_sippo_a", "j_sippo_b", "j_sippo_c", "j_sippo_d", "j_sippo_e" } }),
        // hair: a lock pulled bends like an ear, softer and calmer. Its chains aren't fixed - each character's hair bones
        // are found as it's drawn (LooseChains: HairChains) and one lock at a time is pulled. Last, so the others keep
        // their numbers (sync sends them)
        new("Hair", ZoneKind.Hair, "j_kao", 0.035f, 2.2f, 0.45f, 0f, 70f, 0f, 1.0f, 0f, 20f, 0f, 0f, Array.Empty<string>(),
            Chains: Array.Empty<string[]>()),
    };

    /// <summary>The "anywhere on the body" zone's number.</summary>
    public static readonly int SkinZone = Array.FindIndex(All, z => z.Kind == ZoneKind.Skin);

    /// <summary>Skin a hand can rest on (without pulling): the torso, the thighs, the rest of the body.</summary>
    public static bool Touchable(ZoneKind kind) => kind is ZoneKind.Body or ZoneKind.Skin or ZoneKind.Thighs or ZoneKind.Belly;

    /// <summary>"Rue belly": the belly's own soft bones (iv_fukubu_phys, with its left and right ones carried along)
    /// instead of the lower spine. They sit in the flesh, so they slide and bulge (a turn round themselves barely shows).</summary>
    public static ZoneDef RueBelly =   // (not readonly: the tuning window can change it)
        new("Belly", ZoneKind.Belly, "iv_fukubu_phys", 0.12f, 2.2f, 0.2f, 0.07f, 8f, 1.0f, 0.3f, 1.3f, 4f, 0.07f, 0.04f,
            new[] { "iv_fukubu_phys_l", "iv_fukubu_phys_r", "ya_fukubu_phys" }, FingerAngle: 90f);

    /// <summary>"Thigh jiggle bones": the soft bones inside the thighs (iv_daitai_phys) instead of the leg's thigh bone.
    /// They slide and bulge, like the builder's soft thigh part (which slides them up to 3 cm).</summary>
    public static readonly ZoneDef[] SoftThighs = {
        new("Left thigh", ZoneKind.Thighs, "iv_daitai_phys_l", 0.09f, 4f, 0.28f, 0.03f, 8f, 1.0f, 0.3f, 0.8f, 6f, 0.05f, 0.03f, ThighFlesh("l")[1..], PullLimit: 0.3f, FingerAngle: 180f),
        new("Right thigh", ZoneKind.Thighs, "iv_daitai_phys_r", 0.09f, 4f, 0.28f, 0.03f, 8f, 1.0f, 0.3f, 0.8f, 6f, 0.05f, 0.03f, ThighFlesh("r")[1..], PullLimit: 0.3f, FingerAngle: 180f),
    };
}
