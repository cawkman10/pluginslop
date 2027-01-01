using System;
using System.Numerics;
using Dalamud.Game.ClientState.Objects.Types;

namespace GrabbySlappy;

/// <summary>Somebody under the mouse where something of ours is too, that's big enough to be all round them: they come first, the click is for them.</summary>
/// <param name="holds">The left button's down, in the game's window.</param>
internal sealed class PeopleFirst(Func<bool> holds) {
    private const float Slack = 1.3f, Furthest = 50, Round = 2.1f;   // (body thicknesses; metres, how far off somebody can be, how far from their head all of them is)
    private nint pressed;
    private Vector2 pressedAt;
    private bool down;
    private int frame;

    /// <summary>Who that is. 0: nobody.</summary>
    /// <param name="way">Where the mouse points from the camera.</param>
    /// <param name="before">Only those nearer to the camera than this.</param>
    internal static nint Under(Vector2 mouse, Vector3 camera, Vector3 way, nint you, float before) {
        before = MathF.Min(before, Furthest);
        // (the game has found them there itself: by their name plate too)
        if(Targets.MouseOverTarget is ICharacter { Address: var over } && over != you && ObjectAlive(over) && Vector3.Distance(HeadOf(over), camera) < before) return over;
        // (it looks where they stand, though: on a float, a lap, a ride they're drawn elsewhere)
        nint best = 0; var near = before;
        foreach(var one in Objects) {
            if(one is not ICharacter || one.Address == you || !one.IsTargetable) continue;
            var at = HeadOf(one.Address); var along = Vector3.Dot(at - camera, way);
            if(along < .3f || along >= near || !Root(one.Address, out _, out _, out var scale) || Vector3.Distance(camera + way * along, at) > Round * MathF.Max(scale.Y, .3f)) continue;
            if(BodyUnderMouse(one.Address, mouse) < Slack && !PropHandles.RpBehindWall(camera, at)) (best, near) = (one.Address, along);
        }
        return best;
    }

    /// <summary>(Every frame the mouse is on them) clicked, and the game didn't find them there: your target all the same.</summary>
    internal void Clicks(nint who, Vector2 mouse, int now) {
        var held = holds();
        if(now - frame > 1) (down, pressed) = (held, 0);       // (come over them with the button down already: that press was for something else)
        frame = now;
        if(held && !down) (pressed, pressedAt) = (who, mouse);
        else if(!held && down && pressed == who && Vector2.Distance(mouse, pressedAt) < 6 * UiScale && Targets.MouseOverTarget?.Address != who) Takes(who);
        if(!held) pressed = 0;
        down = held;
    }

    private static void Takes(nint who) {
        foreach(var one in Objects) if(one.Address == who) { if(Client.IsGPosing) Targets.GPoseTarget = one; else if(Targets.Target?.Address != who) Targets.Target = one; return; }
    }

    private static readonly (string A, string B, float Thick)[] BodyBones = {
        ("j_kao", "j_kubi", 0.13f), ("j_kubi", "j_sebo_c", 0.12f), ("j_sebo_c", "j_sebo_b", 0.17f), ("j_sebo_b", "j_sebo_a", 0.16f),
        ("j_sebo_a", "j_kosi", 0.17f), ("j_kosi", "j_asi_a_l", 0.15f), ("j_kosi", "j_asi_a_r", 0.15f),
        ("j_asi_a_l", "j_asi_b_l", 0.09f), ("j_asi_b_l", "j_asi_c_l", 0.07f), ("j_asi_c_l", "j_asi_d_l", 0.06f),
        ("j_asi_a_r", "j_asi_b_r", 0.09f), ("j_asi_b_r", "j_asi_c_r", 0.07f), ("j_asi_c_r", "j_asi_d_r", 0.06f),
        ("j_sebo_c", "j_ude_a_l", 0.07f), ("j_ude_a_l", "j_ude_b_l", 0.06f), ("j_ude_b_l", "j_te_l", 0.05f),
        ("j_sebo_c", "j_ude_a_r", 0.07f), ("j_ude_a_r", "j_ude_b_r", 0.06f), ("j_ude_b_r", "j_te_r", 0.05f),
    };

    /// <summary>How far the mouse is from someone's body on screen, in body thicknesses (under 1: on them).</summary>
    internal static unsafe float BodyUnderMouse(nint actor, Vector2 mouse) {
        var pose = Pose(actor, out _);
        if(pose == null || !Root(actor, out var rootAt, out var rootTurn, out var rootScale) || !CameraPosition(out var camera)) return float.MaxValue;
        var body = HandBody(actor);
        var best = float.MaxValue;
        foreach(var (a, b, thick) in BodyBones) {
            if(!Read(pose, BoneIndex(body, pose, a), out var am, out _) || !Read(pose, BoneIndex(body, pose, b), out var bm, out _)) continue;
            var aw = rootAt + Vector3.Transform(am * rootScale, rootTurn);
            var bw = rootAt + Vector3.Transform(bm * rootScale, rootTurn);
            if(!GameGui.WorldToScreen(aw, out var asn) || !GameGui.WorldToScreen(bw, out var bsn)) continue;
            // (how thick that is on screen: the middle, and a point that far off it across the view)
            var mid = (aw + bw) / 2;
            var across = SafeNormal(Vector3.Cross(Vector3.UnitY, mid - camera), Vector3.UnitX) * thick * rootScale.Y;
            if(!GameGui.WorldToScreen(mid, out var midOn) || !GameGui.WorldToScreen(mid + across, out var sideOn)) continue;
            var pixels = MathF.Max(Vector2.Distance(midOn, sideOn), 6f);
            best = MathF.Min(best, DistanceToSegment(mouse, asn, bsn) / pixels);
        }
        return best;
    }

    private static Vector3 HeadOf(nint who) => HereAndThere.HeadAt(who) ?? (Root(who, out var at, out _, out var scale) ? at + Vector3.UnitY * (1.5f * scale.Y) : new(float.MaxValue));
}
