using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using System.Text.Json;
using TrunkLean = Ape.TrunkLean;

namespace GrabbySlappy;

/// <summary>Each part of a pair's state is read on its own. A failure costs only that part, and is said once per pair and part.</summary>
internal sealed class StateIn(StateIn.Part[] parts) {
    /// <summary>Named state-packet deserializer callback for one feature of a paired player.</summary>
    internal readonly record struct Part(string Name, Action<RemotePlayer, JsonElement> Read);
    private readonly HashSet<string> failedSaid = new();

    internal void Read(RemotePlayer remote, JsonElement state) {
        using(MessageWords.Read(state)) foreach(var part in parts) {
            try { part.Read(remote, state); }
            catch(Exception ex) {
                if(failedSaid.Add($"{remote.Uid} {part.Name}")) Log.Warning(ex, $"[sync] {APair(remote.Uid)}: their {part.Name} couldn't be read - the rest is taken");
            }
        }
    }

    internal void Skipped(string uid, Exception ex) {
        if(!failedSaid.Add(uid)) return;
        if(uid.Length == 0) Log.Warning($"[sync] a message couldn't be read - skipped ({ex})");
        else Log.Warning($"[sync] {APair(uid)} sent something unreadable - skipped ({ex})");
    }
}

/// <summary>Synced state container for one paired player, holding their actor link and per-feature sync sides.</summary>
internal sealed class RemotePlayer {
    public string Uid = string.Empty;                    // their sync code
    public string Ident = string.Empty;                  // (their character's hash)
    public nint BoundActor;                              // actual local actor, before any display copy
    public nint Owner { get; private set; }              // their character here (0: not around)
    public int Status;                     // (what's over their name, 0: nothing - CharacterStatus.cs)
    public readonly FightSide Fight = new();             // their side of a fight (Fight.cs)
    public readonly HandSlots Hands = new();

    internal GrabsSide Grabs = new();
    internal GamesSide Games { get; } = new();
    internal ConsentSide Consent = new();
    internal readonly CarrySide Carry = new();
    internal readonly HandSide Hand = new();
    internal readonly MinionSide Minion = new();
    internal readonly WalkSide Walk = new();
    internal LeashesSide Leashes = new();
    internal KissSide Kiss = new();
    internal ExpressionSide Expression = new();
    internal DanglesSide Dangles = new();
    internal CrouchingSide Crouching = new();
    internal StandingSide Standing = new();
    internal DrinkSide Drink = new();
    internal PassingOutSide PassingOut = new();
    internal PropsSide Props = new();
    internal PhoneSide Phone = new();
    internal SignsSide Signs = new();
    internal EmoteSide Emote = new();

    internal void ShowOn(nint actor, nint copy) {
        BoundActor = actor;
        Owner = copy != 0 ? copy : actor;   // (walking with you as a copy: their hands drawn on the copy)
    }

    // (a leash with nobody holding it is read as somebody's. Keep who they were and what they
    // asked for: RemoteHands puts it back if the same one comes into sight again)
    internal void ClearOwner() {
        Hands.Clear();
        if(Leashes.LeashLines.Count != 0) Leashes.LeashLines = new();
        Owner = 0;
    }

    internal struct GrabsSide {
        public GrabsSide() { }
        internal readonly float[] FreeSwing = new float[2];   // (their elbows, by hand: ElbowHandle.cs, FreeElbow.cs)
        internal readonly TouchSaid?[] Touch = new TouchSaid?[2];   // (their hands on people: PeopleHands.cs)
        internal readonly int[] Slapped = new int[2];          // (...the last slap of each that's been shown)
        internal readonly double[] TouchTried = new double[2];
        internal bool GrabTwist = true;                        // (they turn toward what they grab)
        internal TrunkLean Lean;                               // (their upper body leant for a told arm, "nl")
    }

    internal struct ConsentSide {
        public ConsentSide() { }
        internal readonly HashSet<string> TouchDenies = new(), TouchAllows = new();   // (whose grabs and slaps they've turned off - "*": everyone's but those - HandConsent.cs)
        internal bool Refuses(string ident) => TouchDenies.Contains(ident) || (TouchDenies.Contains("*") && !TouchAllows.Contains(ident));
        internal RefusedBy? Throws;                     // (the same for thrown items and 18+ fluids - null: not said, as Touch)
        internal bool RefusesThrows(string ident) => Throws?.Refuses(ident) ?? Refuses(ident);
    }

    internal struct LeashesSide {
        public LeashesSide() { }
        internal List<LeashLine> LeashLines = new();
    }

    internal struct KissSide {
        public KissSide() { }
        internal Vector3? LipsOffset;   // (their lips moved off where they're found - clicked on their side, metres-ish, the head's axes)
    }

    internal struct ExpressionSide {
        public ExpressionSide() { }
        internal (int Style, float Strength, bool Tongue, bool Drool, float Mouth, float Cheeks, int MouthStyle)? IdleFace;
        internal bool IdleFaceInEmotes = true;   // (their idle face worn over an animation's own expression too - as they set it)
        internal float IdleTongueLift, IdleTongueSide;   // (their tongue tipped up / down, degrees - the DPS faces', the idle face's)
        internal ushort Face;                                  // (the face pose they hold - Expressions.cs; 0: none)
        internal int FacePlays;                      // (how their hold's drawn - eased to PhoneHeld, not snapped)
    }

    internal struct DanglesSide {
        public DanglesSide() { }
        internal float[] DangleStrength = { 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f };
        internal int DangleStyle;                              // (how their loose parts move - Dangle.cs LooseStyles)
        internal int Dangle;                                   // (which of their parts hang loose - Dangle.cs)
        internal int DangleSides;                              // (...one side only, of those with two - Dangle.cs DangleSideBits)
    }

    internal struct CrouchingSide {
        internal float Crouch;                                 // (how far down they've crouched by hand - Crouch.cs)
    }

    internal struct StandingSide {
        internal (Vector3 At, int Round)? Stood;            // (...and where they are themselves then, as they say)
        internal LeanStood? Stance;                         // (where they've stepped to, no hand on it: SurfaceBody.cs)
        internal LegPose[]? Legs;                           // (their legs put by hand there: LegHandle.cs)
        internal LeanSaid[]? Leans;                         // (their hands on things: Leans.cs)
    }

    internal struct DrinkSide {
        public DrinkSide() { }
        internal float Drunk, High, Wired;       // (how drunk, how high they are, how much caffeine's in them: RpDrunk.cs)
        internal int TipsySeed = 1;
        internal bool TipsyWalks = true;
    }

    internal struct PassingOutSide {
        internal OutBody? Out, OutShown;         // (passed out, as they say: RpPassOut.cs; as it's shown here: RpOutShown.cs)
        internal float OutWave, OutWaveShown, OutSeenFor;   // (...or about to; how long they've been about)
    }

    internal struct PropsSide {
        public PropsSide() { }
        internal List<RpSaid> RpProps = new();   // (what they hold: RpSync.cs)
        internal (string Key, int What, int N)? RpShares; internal int RpSharesSeen; internal double RpSharesAt;   // (a hand of theirs on its way to what you hold out; not now: RpSharing.cs)
        internal bool RpAsks; internal long RpMissesFrom, RpAskedAt;   // (they've not heard all of mine; since when there's one of theirs I don't know what it is - 0: none; when theirs was last seen to)
        internal Dictionary<int, (int As, RpSaid Said)>? RpKnown;   // (...each as last heard of: RpTold.cs)
    }

    internal struct PhoneSide {
        public PhoneSide() { }
        internal bool PhoneUp;                                 // (their selfie phone up - Phone.cs)
        internal readonly PhoneGlide PhoneGlide = new();        // (where they say it is, played back smoothly - the four below as it's drawn now)
        internal string PhoneLook = string.Empty;
        internal Vector3? PhoneStick;   // (their selfie stick: from the grip to its far end, their body's frame - null: none)
        internal float PhoneStickSwing = StickSwingUsual;   // (how far their elbow's swung out, holding the stick - radians)
        internal Vector3? PhoneFaces;   // (the way its screen faces in a selfie, their body's frame - null: at their face)
        internal PhonePose? PhoneHeld;                         // (how they hold it - their "Me"; null: an older plugin, yours used)
        internal Vector3 PhoneOffsetShown = new(float.NaN);
        internal bool PhoneLevel;                              // (said from the way they face, their lean left out - a selfie)
        internal float PhoneLevelShown;
        internal bool PhoneFilming;                            // (they film with its back camera - PhoneBack.cs)
        internal float[]? PhoneHeldShown;
        internal int PhoneHand;                                // (their phone hand: 0 left, 1 right - mirrored)
        internal float PhoneSize = float.NaN;                  // (their phone's size; NaN: not said - yours used)
    }

    internal struct SignsSide {
        public SignsSide() { }
        internal readonly float[] SignSwing = new float[2];   // (their elbows, by hand: ElbowHandle.cs, FreeElbow.cs)
        internal int Sign;                                     // (the hand sign they're making - HandSigns.cs; 0: none)
        internal SignPlace? SignHeld;
        internal SignChoice? RaisedSign;
        internal Vector3? PointAim;
        internal readonly (Vector3 Move, Quaternion Turn, Vector3 Elbow)?[] SignEdit = new (Vector3, Quaternion, Vector3)?[2];   // (their sign's edit, each hand: SignEdit.cs)
    }

    internal struct EmoteSide {
        internal DuoState? Duo;
        internal int AnsweredDuoToken;
        internal (int Token, DuoStage Stage, bool Parsed) LastDuoTrace;
    }
}

/// <summary>Pairs' hands and leashes on what they hold here, as their states say (HandsSync, LeashSync).</summary>
internal sealed class RemoteHands(Pairs pairs, PairRoster roster, RemoteStates remoteStates, Companions companions) {
    /// <summary>Every frame (UI thread): which character here each pair is.</summary>
    internal void Update() {
        foreach(var (uid, remote) in pairs.ByCode) {
            if(roster.AccessOf(uid) == PairAccess.None) { remoteStates.Drop(uid); continue; }
            if(!roster.OwnerOf(uid, out var owner)) { remote.ClearOwner(); continue; }
            if(remote.BoundActor != 0 && remote.BoundActor != owner) { remoteStates.Drop(uid); continue; }
            remote.ShowOn(owner, companions.PairCopyOf(owner));
        }
    }
}
