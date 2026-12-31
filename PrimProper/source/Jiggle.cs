using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;
using OralSet = (bool Bob, float BobSpeed, float BobFrom, float BobTo, bool Lick, float LickSpeed, float LickLength, bool Tongue, float LickVolume);

namespace GrabbySlappy;

// Jiggle under DPS: soft flesh simulated on top of the animation, both bodies. Each soft part a weight a few centimetres
// along its bone, pulled after it by a spring (how fast it bounces back, how soon that dies down); how far the weight
// trails is the part's movement - a swing, a slide, a twist - rounded off near its most. Impacts - the shaft's base
// reaching the opening, one per thrust - shove every part (spread over 4 frames, so it reads as a shove, not a snap), as
// hard as the two closed in. The belly swells instead: on the one being entered it follows how deep the shaft is - up
// going in, held while inside, down coming out - with a wobble on each impact. The giver's doesn't.
internal sealed partial class Jiggles() {
}
