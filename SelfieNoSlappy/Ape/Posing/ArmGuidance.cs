using System.Numerics;
using static Ape.Posing.TwoBone;

namespace Ape.Posing;

public static partial class ArmPlacer
{

    /// <summary>Chest-relative collar turn. Direction points outward (+X left), height and forward are in arm lengths.
    /// Supply the lift and reach amplitudes and any initial reach in degrees.</summary>
    public static Quaternion Collar(Vector3 direction, float height, float forward, float liftDegrees, float forwardDegrees,
        float leadDegrees = 0)
    {
        var outward = direction.X < 0 ? -1 : 1;
        var lift = liftDegrees * MotionMath.SmoothStep(Math.Clamp((height + .20f) / 1.08f, 0, 1));
        var reach = leadDegrees + forwardDegrees * MotionMath.SmoothStep(Math.Clamp((forward - .25f) / .64f, 0, 1));
        return Quaternion.CreateFromAxisAngle(Vector3.UnitY, -outward * reach * ArmRig.Degree) *
            Quaternion.CreateFromAxisAngle(Vector3.UnitZ, outward * lift * ArmRig.Degree);
    }

    /// <summary>A wrist asked for in model space, brought along its line from the shoulder to at most that many metres from it.</summary>
    public static Vector3 Within(Vector3 shoulder, Vector3 wrist, float most)
    {
        var line = wrist - shoulder;
        float far = line.Length();
        return far > most && far > 0 ? shoulder + line * (most / far) : wrist;
    }

    /// <summary>Orient a grip across an axis. The offset in metres runs along the fingers then out of the palm.
    /// The returned frame has fingers on Z and palm on Y. Supply a signed axis and a downwards pole.</summary>
    public static bool FitAxis(in ArmHang hang, Vector3 point, Vector3 axis, Vector3 pole, Vector2 offset, out ArmAsked asked,
        float swingRadians = 0, Vector3 fingerBias = default)
    {
        asked = default;
        if (!Usable(hang, point, pole, Quaternion.Identity) || MathF.Min(hang.Upper, hang.Fore) < .001f || axis.LengthSquared() < 1e-10f ||
            !float.IsFinite(axis.LengthSquared() + offset.LengthSquared() + swingRadians + fingerBias.LengthSquared())) return false;
        axis = Vector3.Normalize(axis);
        var wrist = point;
        var fingers = Across(Vector3.UnitY, axis) ?? Vector3.UnitZ;
        var palm = Vector3.Zero;
        var bend = pole;
        for (int i = 0; i < 4; i++)
        {
            var line = wrist - hang.Shoulder;
            var way = Unit(line, axis);
            var far = Math.Clamp(line.Length(), MathF.Abs(hang.Upper - hang.Fore) + .001f,
                MathF.Max(.01f, hang.Upper + hang.Fore - .001f));
            var cos = Cosine(hang.Upper, hang.Fore, far);
            bend = Across(pole, way) ?? Across(Vector3.UnitZ, way) ?? Vector3.UnitX;
            bend = Vector3.Transform(bend, Quaternion.CreateFromAxisAngle(way, swingRadians));
            var elbow = hang.Shoulder + way * hang.Upper * cos + bend * hang.Upper * MathF.Sqrt(1 - cos * cos);
            var fore = Unit(hang.Shoulder + way * far - elbow, way);
            fingers = Across(fore + fingerBias, axis) ?? fingers;
            palm = Vector3.Cross(fingers, axis);
            wrist = point - palm * offset.Y - fingers * offset.X;
        }
        asked = new(wrist, ArmSample.Frame(fingers, palm), bend, 0);
        return true;
    }

    /// <summary>Apply wrist bend, side and twist in degrees, then axial upper and forearm turns.
    /// The upper turn affects only its skin. The forearm carries the hand and helpers. Fingers and palm are model directions,
    /// by default those of the hand bone: X on either arm, and -Z on the left or Z on the right. Pass measured ones when available.</summary>
    public static PlacedArm Adjust(ArmBones bones, in PlacedArm placed, Vector3 wristDegrees, Vector2 axialDegrees,
        Vector3 fingers = default, Vector3 palm = default)
    {
        if (!placed.Found || !ValidArm(placed.Arm) || !float.IsFinite(wristDegrees.LengthSquared() + axialDegrees.LengthSquared() +
            fingers.LengthSquared() + palm.LengthSquared())) return default;
        var a = placed.Arm;
        palm = Unit(palm, Vector3.Transform(-bones.Out * Vector3.UnitZ, a.Hand));
        if (fingers == default) fingers = Vector3.Transform(Vector3.UnitX, a.Hand);
        var along = Across(fingers, palm) ?? Across(Vector3.UnitX, palm) ?? Vector3.UnitZ;
        var sideways = Unit(Vector3.Cross(palm, along), Vector3.UnitZ);
        Quaternion Twist(Vector3 axis, float degrees) =>
            Quaternion.CreateFromAxisAngle(axis, Math.Clamp(degrees, -180, 180) * bones.Out * ArmRig.Degree);
        var bend = Quaternion.CreateFromAxisAngle(sideways, Math.Clamp(wristDegrees.X, -180, 180) * ArmRig.Degree);
        var wrist = Quaternion.Normalize(Twist(along, wristDegrees.Z) * Twist(palm, wristDegrees.Y) * bend);
        var upper = Twist(Vector3.Normalize(a.Elbow - a.Shoulder), axialDegrees.X);
        var fore = Twist(Vector3.Normalize(a.Wrist - a.Elbow), axialDegrees.Y);
        static Quaternion Changed(Quaternion delta, Quaternion start) =>
            delta == Quaternion.Identity ? start : Quaternion.Normalize(delta * start);
        return placed with
        {
            Arm = a with { Upper = Changed(upper, a.Upper), Fore = Changed(fore, a.Fore), Hand = Changed(fore * wrist, a.Hand) },
            ElbowHelper = Changed(fore, placed.ElbowHelper),
            WristHelper = Changed(fore, placed.WristHelper)
        };
    }
}
