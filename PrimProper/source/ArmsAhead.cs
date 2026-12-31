namespace GrabbySlappy;

/// <summary>What the arms (Arms, ArmHold.cs) need before their frame: whose bodies to have ready.</summary>
internal sealed class ArmsAhead(Pairs pairs, Arms arms) {
    private readonly ArmDemand demand = new();

    /// <summary>(Every frame, UI) the arms' bodies.</summary>
    /// <param name="grabKeys">The grab keys are held, the mouse on the world.</param>
    internal void UpdateArmBody(bool grabKeys) {
        PreparePlacedArms();
        var me = Moment.GPosing ? 0 : Moment.You?.Address ?? 0;
        demand.Clear();
        arms.UpdateArmBodies(me, demand, 0, grabKeys, false);
    }

    /// <summary>Ready before the first reach, also in GPose where there's no measured body.</summary>
    private void PreparePlacedArms() {
        if(SelfActor() is { } self) PrepareArmContact(self.Address);
        foreach(var remote in pairs.All)
            if(remote.Owner != 0 && (remote.Phone.PhoneUp || remote.Signs.RaisedSign != null ||
               remote.Grabs.FreeSwing[0] != 0 || remote.Grabs.FreeSwing[1] != 0)) PrepareArmContact(remote.Owner);
        // (one first seen in the bone update: a prop, a sign in a crowd, a body redrawn)
        foreach(var body in handBodies.Values) body.PrepareArmsAsked();
    }

    /// <summary>The thickness available to an arm put somewhere.</summary>
    private void PrepareArmContact(nint who) {
        if(who == 0 || PrepareArmRig(who) is not { } pair) return;
        HandBody(who).PrepareObstacles(pair, MeasuredFor(who, ask: false)?.Shape);
    }
}
