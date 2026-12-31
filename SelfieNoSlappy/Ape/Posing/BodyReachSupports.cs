using System.Numerics;

namespace Ape.Posing;

public static partial class BodyReach
{

    private readonly partial struct Leg
    {

        // The pelvis carries the leg into the bow. Its pin and the desired foot turn stay behind.
        public Leg(in ReachFrame frame, ReachRig.Leg bones, FootTarget? foot, Quaternion hinge) : this(frame, bones, foot)
        {
            if (hinge == Quaternion.Identity)
                return;
            var body = frame.Model[frame.Rig.Body].Position;
            hip = body + Vector3.Transform(hip - body, hinge);
            original = Vector3.Transform(original, hinge);
            upper = Vector3.Transform(upper, hinge);
            lower = Vector3.Transform(lower, hinge);
            turn = Quaternion.Normalize(turn * Quaternion.Conjugate(hinge));
        }
    }
}
