using System.Numerics;

namespace Ape.Posing;

/// <summary>How far an elbow may swing from where it is, in degrees: inward (0 or less) and outward (0 or more).</summary>
public readonly record struct ElbowRoom(float In, float Out)
{
    /// <summary>As much of <paramref name="swing"/> as there is room for.</summary>
    public float Within(float swing) => Math.Clamp(ElbowSolver.Wrap(swing), In, Out);
}

/// <summary>
/// An arm dragged at its elbow or forearm: the hand keeps its place and its turn. With shoulder, wrist and both lengths fixed the elbow can only go
/// round the line between shoulder and wrist, so a drag is one angle, the swing. It goes as far as the shoulder and the wrist stay inside
/// <see cref="ArmLimits.Keep"/>; an arm the pose has past that already may stay so, but gets no further out. On a nearly straight arm the circle is
/// small and the elbow hardly moves. Pure.
/// </summary>
public static partial class ElbowSolver
{
    /// <summary>How fast a swing that is followed goes round, degrees a second: its room can jump on a body that moves.</summary>
    public const float SwingPace = 360;

    // The steps the room is looked for in, and how exactly its edge is found, degrees.
    private const float Step = 3, Edge = .05f;
    // How far an elbow cut off from its room gives way before it goes back to it, degrees.
    private const float Give = 15;
    // Float noise in a strain.
    private const float Noise = 1e-4f;

    /// <summary>
    /// How far the elbow may swing from where <paramref name="start"/> has it: the unbroken stretch round the start, half a turn either way at most.
    /// </summary>
    public static ElbowRoom Room(ArmBones arm, in ArmTurns start)
    {
        var from = ArmLimits.Keep(arm.Angles(start));
        var most = new Vector2(MathF.Max(1, from.Shoulder), MathF.Max(1, from.Wrist)) + new Vector2(Noise);
        return new(-Reach(arm, start, most, -1), Reach(arm, start, most, 1));
    }

    private static float Reach(ArmBones arm, in ArmTurns start, Vector2 most, int way)
    {
        for (var far = Step; far <= 180; far += Step)
        {
            if (Fits(arm, start, most, way * far))
                continue;
            var (inside, outside) = (far - Step, far);
            while (outside - inside > Edge)
            {
                var middle = (inside + outside) / 2;
                if (Fits(arm, start, most, way * middle))
                    inside = middle;
                else
                    outside = middle;
            }
            return inside;
        }
        return 180;
    }

    /// <summary>
    /// A swing kept on an arm that moves, one frame on: toward <paramref name="asked"/> as far as the arm has room for it, at <see cref="SwingPace"/>.
    /// <paramref name="start"/> is the arm without it in this frame, <paramref name="was"/> what this gave the frame before (null: straight there).
    /// </summary>
    /// <param name="seconds">Since the last frame.</param>
    /// <param name="room">How far the elbow could go now: hold a drag's own value to it.</param>
    public static float Follow(ArmBones arm, in ArmTurns start, float asked, float? was, float seconds, out ElbowRoom room)
    {
        room = Room(arm, start);
        asked = float.IsFinite(asked) ? Wrap(asked) : 0;
        var swing = room.Within(asked);
        if (was is not { } last)
            return swing;
        // Cut off from the start by a narrow place that has just come up, though it is natural where it is or a little nearer: it stays there, or it
        // would wave to and fro on a body that breathes.
        if (last * asked > 0 && MathF.Abs(asked) >= MathF.Abs(last))
            for (var (at, side) = (MathF.Abs(last), MathF.Sign(last)); at > MathF.Abs(swing) && at > MathF.Abs(last) - Give; at -= 1)
                if (Fits(arm, start, new(1.02f), at * side))
                {
                    swing = at * side;
                    room = new(MathF.Min(room.In, swing), MathF.Max(room.Out, swing));
                    break;
                }
        // Through its room, not round the back, which may be shorter; all the way round is open only without any limit.
        var most = seconds > 0 ? SwingPace * MathF.Min(seconds, .1f) : 0;
        var on = room.Out - room.In < 360 ? swing - last : Wrap(swing - last);
        return Wrap(last + Math.Clamp(on, -most, most));
    }

    private static bool Fits(ArmBones arm, in ArmTurns start, Vector2 most, float swing)
    {
        var strain = ArmLimits.Keep(arm.Angles(start.Swung(arm, swing)));
        return strain.Shoulder <= most.X && strain.Wrist <= most.Y;
    }

    internal static float Wrap(float degrees) => MathF.IEEERemainder(degrees, 360);
}
