using System.Collections.Generic;

namespace GrabbySlappy;

/// <summary>(The bone update) crouching, and what's posed after it in the same go: legs and phones.</summary>
internal sealed class KissFrame(KissBones kissBones, Stances stances, CrouchFrame crouch, PhonePoser phonePoser, Perf perf) {
    internal void Apply() {
        stances.MouthsDone();
        using(perf.Time("kiss: crouch")) crouch.AfterKisses();
        using(perf.Time("kiss: stances held")) { stances.HandsBowsLeft(); stances.KissStancesHold(); }
        using(perf.Time("kiss: phones after")) phonePoser.ApplyPhonesLate();
        using(perf.Time("kiss: record")) kissBones.KissRecord();
    }
}
