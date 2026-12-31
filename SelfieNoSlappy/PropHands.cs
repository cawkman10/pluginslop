using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Ape.Posing;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace PhoneSelfie;

// The arms that hold a prop: the arm to it, the fingers round it, the hand as it ends up. Which props there are: RpProps.cs.
internal sealed partial class PropHands() {

    // (the same for everyone: what a hand does by itself goes by it)
    internal static double RpClock => (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds % 8640000;
}
