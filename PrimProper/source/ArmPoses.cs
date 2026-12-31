using System.Linq;
using System.Numerics;
using Ape.Posing;

namespace GrabbySlappy;

// Where the elbow goes, from example poses (two characters, posed in Blender): hugs face to face
// and from behind - round the upper back, round the waist, low on the waist, hands on the breasts / the butt - and
// reaching across yourself to the other side (breast, waist, cheek). Each: the way from the shoulder to the wrist and the
// elbow's way round that line (model space: X your left, Y up, Z forward; the left arm - the right one mirrored).
// The nearest examples to where the hand is going give the elbow - round the other body, not through it.
internal sealed partial class Arms {

    /// <summary>The worked-out examples used too (the settings' "More elbow examples") - off: only the posed ones.</summary>
    internal static void UseMoreArmExamples(bool on) => moreArmExamples = on;
    private static bool moreArmExamples = true;
}
