using System;

namespace GrabbySlappy;

/// <summary>What of ours is going on, yours and your pairs', looked at once a frame and once more after they've been heard: what a part of the frame goes by
/// to know there's nothing for it to do (FrameSteps: Busy). Rather too much than too little: where it isn't sure, something's going on.</summary>
internal sealed class Quiet(Settings config, Pairs pairs, Phone phone, Fight fight, Leans leans, Props props, Holds holds, Crouching crouching, Tipsiness tipsiness, PairEmotes pairEmotes, PeopleHands touches) {
    /// <summary>Out, somebody's, or on its way in.</summary>
    internal bool Phones { get; private set; } = true;
    internal bool Fights { get; private set; } = true;
    /// <summary>A hand on something, somebody drunk, crouched, passed out.</summary>
    internal bool Bodies { get; private set; } = true;
    /// <summary>...every one of those but hands that just lie on somebody: what needs its bones worked out in every frame (Between.cs).</summary>
    internal bool Moves { get; private set; } = true;
    internal bool Signs { get; private set; } = true;
    internal bool Dangles { get; private set; } = true;
    /// <summary>A hand on somebody.</summary>
    internal bool Hands { get; private set; } = true;
    /// <summary>A pair's elbow, swung.</summary>
    internal bool Swings { get; private set; } = true;
    private bool theirProps = true;
    internal bool Gpose { get; private set; } = true;
    internal bool Props => props.Count > 0 || theirProps || props.Games.Any() || Phones;

    /// <summary>Somebody carried, hands in each other's, somebody walked or asked about it.</summary>
    internal bool Walks { get; private set; } = true;
    internal required Func<bool> Together { private get; init; }

    internal bool All => !(Walks || Phones || Fights || Bodies || Signs || Dangles || Hands || Swings || Gpose || Props);

    internal void Look() {
        Gpose = Moment.GPosing;
        bool phones = phone.IsOut || Gpose, fights = fight.Active || Gpose, signs = pairEmotes.CurrentDuo != null || Gpose, dangles = config.DangleParts != 0 || Gpose, held = Held(holds.Own) || touches.Lively || Gpose;
        var bodies = leans.Any || tipsiness.Drunk > 0 || tipsiness.High > 0 || tipsiness.Wired > 0 || tipsiness.Everyone.Count > 0 || crouching.Yours > 0 || Gpose;
        var walks = Together() || Gpose;
        bool swings = false, theirs = false, touched = touches.Any;
        foreach(var r in pairs.All) {
            if(r.Owner == 0) continue;
            phones |= r.Phone.PhoneUp;
            fights |= r.Fight.In || r.Fight.Down;
            signs |= r.Signs.RaisedSign != null || r.Emote.Duo != null;
            dangles |= r.Dangles.Dangle != 0;
            held |= Held(r.Hands);
            swings |= r.Grabs.FreeSwing[0] != 0 || r.Grabs.FreeSwing[1] != 0;
            theirs |= r.Props.RpProps.Count > 0;
            walks |= r.Minion.On || r.Carry.Carries.Count > 0 || r.Hand.Any || r.Hand.AsksMe || r.Walk.Lead != null;
            touched |= r.Grabs.Touch[0] != null || r.Grabs.Touch[1] != null;
            bodies |= r.Standing.Leans is { Length: > 0 } || r.Standing.Stance != null || r.Standing.Legs != null || r.Drink.Drunk > 0 || r.Drink.High > 0 || r.Drink.Wired > 0 ||
                r.PassingOut.Out != null || r.PassingOut.OutShown != null || r.Crouching.Crouch > 0;
        }
        Walks = walks;
        (Phones, Fights, Signs, Dangles, Hands, Bodies, Moves, Swings, theirProps) = (phones, fights, signs, dangles, held, bodies || touched, bodies || touches.Any && !touches.Steady, swings, theirs);
    }

    private static bool Held(HandSlots hands) => hands[0] != null || hands[1] != null;
}
