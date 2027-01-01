using System;
using System.Text;

namespace GrabbySlappy;

// What pairs are told about you, and what's read of theirs: which class writes and reads each word of a state.
public sealed partial class Plugin {
    /// <summary>Who writes your state, in the order the words have (StateOut.cs): a new one last. What a word that isn't there means to a pair, and
    /// whether it may be left out: StateTrim.cs.</summary>
    private StateOut MakeStateOut() => new([
        new("hands", touches.State),   // (first, and always said: without "h" an original doesn't read the state)
        new("no", refusals.State),
        new("hold hands", text => { consents.HandsState(text); text.Append(",\"lg\":").Append(letGo.Count); }),
        new("carry", carrying.State),
        new("lead", leading.State),
        new("touch", consents.Touch.State),
        new("lean", () => arms.ArmLeanState(hands)),
        new("pair emote", pairEmotes.DuoPacket),
        new("status", characterStatus.State),
        new("session", text => text.Append(",\"ses\":").Append(serverLink.Session)),
        new("phone", phone.State),
        new("sign", signs.SignState),
        new("elbows", () => grabbing.FreeElbowState(gposeSession.WasGposing)),
        new("face", () => heldFaces.State(phone.IsOut)),
        new("crouch", crouching.State),
        new("dangle", () => DangleState(config)),
        new("fight", fight.FightState),
        new("props", (text, without) => text.Append(propWords.RpState(without))),
        new("tipsiness", () => tipsiness.State()),
        new("passing out", passedOut.State),
        new("leans", () => leans.LeanState(standing.Level)),
        new("stance", () => standing.State()),
        new("legs", legHandles.LegsState),
        new("idle face", () => IdleFaceState(mainConfig, phone.IsOut, heldFaces.Mine != 0)),
        new("games", () => games.Say()),
        new("minion", minions.State),
    ], json => serverLink.TrySendState(json), pairEmotes.DuoStamp, propWords.RpTellSome);

    private StateIn MakeStateIn() => new([
        // (what they agree to, what they refuse and their letting go: before anything else)
        new("hands", PeopleHands.Receive),
        new("hold hands", (r, d) => { Consents.HandsHeard(r, d, pairRoster.Uid); heldHands.HearLetGo(r, d); }),
        new("carry", carrying.Receive),
        new("lead", Leading.Receive),
        new("asks", (r, d) => refusals.Receive(r, d, touches)),
        new("touch", consents.Touch.ReceiveTouch),
        new("pair emote", (r, d) => {
            r.Emote.Duo = ReceiveDuo(d, r.Emote.Duo, serverLink.Replaying);
            if(LoggingOn) pairEmotes.TraceDuoReceived(r, d);
        }),
        new("phone", phone.Receive),
        new("sign", Signs.ReceiveSign),
        new("elbows", Grabbing.ReceiveFreeElbow),
        new("face", heldFaces.Receive),
        new("crouch", static (r, d) => r.Crouching.Crouch = Crouching.Read(d)),
        new("dangle", ReceiveDangle),
        new("idle face", ReceiveIdleFace),
        new("status", static (r, d) => r.Status = StatusLine.Known(Int(d, "stl", 0))),
        new("props", PropWords.ReceiveRpProps),
        new("tipsiness", Tipsiness.Receive),
        new("passing out", passedOut.Receive),
        new("standing", static (r, d) => r.Standing.Stood = ReadStood(d)),
        new("leans", Leans.ReceiveLeans),
        new("stance", static (r, d) => { if(ReadStance(d) is var stood && stood != r.Standing.Stance) r.Standing.Stance = stood; }),
        new("legs", static (r, d) => { if(LegHandles.ReadLegs(d) is var legs && !(legs != null && r.Standing.Legs != null && legs[0] == r.Standing.Legs[0] && legs[1] == r.Standing.Legs[1])) r.Standing.Legs = legs; }),
        new("lean", static (r, d) => r.Grabs.Lean = ReadLean(d)),
        new("fight", fight.ReceiveFight),
        new("games", GameHub.Hear),
        new("minion", Minions.Receive),
    ]);
}
