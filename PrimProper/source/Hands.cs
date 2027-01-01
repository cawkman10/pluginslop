using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Ape.Posing;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Interface.Utility;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace GrabbySlappy;

/// <summary>Reasons a held hand transitions into releasing and optionally lets its pulled body part spring back.</summary>
internal enum HandRelease {
    Mouse, ActorChanged, HandsParted, OtherUse, GPose, All, Guard, SharedPart,
    Unlocked, Refused, TailDragEnded, Lean, GrabEnded, DpsEnded, Replaced, LastHand, SlapLanded, Test,
}

// (one thread can be posing an actor while another sends your own hands to pairs)
/// <summary>Thread-local context naming which actor and hand slots the current pose or input pass operates on.</summary>
internal readonly record struct Acting(HandSlots Hands, IGameObject? Actor = null) {
    internal static Acting? Current => Scope.Current;
    internal IGameObject? Self => Actor ?? SelfActor();

    // (also for the helpers that ask SelfActor while the mouse or the arms are worked out)
    internal Scope Begin() => new(this);
    internal readonly ref struct Scope {
        [ThreadStatic] private static Acting? current;
        internal static Acting? Current => current;
        internal static void Clear() => current = null;

        private readonly Acting? before;
        internal Scope(Acting acting) {
            before = current;
            current = acting;
        }
        public void Dispose() => current = before;
    }
}

/// <summary>Who has each hand. A set stays the same while it is being posed, even when a hand in it lets go.</summary>
internal sealed partial class Holds {
    private readonly Pairs pairs;
    private readonly Action<nint> stopLeading;
    private readonly Action<HandHold> startGrip;
    private readonly Action<nint> faceNow;
    private readonly HandSlots handsOwn = new();

    internal Holds(Pairs pairs, Action<nint> stopLeading, Action<HandHold> startGrip, Action<nint> faceNow) {
        this.pairs = pairs;
        this.stopLeading = stopLeading;
        this.startGrip = startGrip;
        this.faceNow = faceNow;
    }

    // (the map stays here. Its own enumerator: no box each frame)
    internal readonly struct View<TKey, TValue>(Dictionary<TKey, TValue> all) where TKey : notnull {
        public Dictionary<TKey, TValue>.Enumerator GetEnumerator() => all.GetEnumerator();
        internal Dictionary<TKey, TValue>.ValueCollection Values => all.Values;
        internal int Count => all.Count;
        internal bool TryGetValue(TKey key, out TValue value) => all.TryGetValue(key, out value!);
        internal TValue? GetValueOrDefault(TKey key) => all.GetValueOrDefault(key);
    }

    /// <summary>That hand's on a person (PeopleHands.cs).</summary>
    internal Func<nint, int, bool> OnSomebody { private get; set; } = static (_, _) => false;
    internal HandSlots Own => handsOwn;
    internal Acting ActingNow => Acting.Current ?? new Acting(handsOwn);

    /// <summary>That hand's on someone: a prop in it is out of the way till it's back.</summary>
    internal bool Stowed(nint who, int side) {
        if(OnSomebody(who, side)) return true;
        var held = SelfActor()?.Address == who ? ActingNow.Hands : pairs.For(who)?.Hands;
        return held != null && held[side] is { Releasing: false };
    }

    internal void ClearHands(HandSlots hands) {
        for(var s = 0; s < 2; s++) { hands.Drop(s); parkedHands[s] = null; }
    }
    internal HandHold? HandOn(HandSlots hands, nint actor, int zone) {
        foreach(var hold in hands) if(hold != null && !hold.Releasing && !hold.Away && !hold.Finger && hold.Actor == actor && hold.Zone == zone) return hold;
        return null;
    }

    /// <summary>Any hand holding this part - yours or a paired player's.</summary>
    internal HandHold? AnyHandOn(nint actor, int zone) {
        // (never a fingering hand: it has the hole, not the part - a shaft there too is left as it is)
        if(HandOn(ActingNow.Hands, actor, zone) is { } mine) return mine;
        foreach(var remote in pairs.All)
            foreach(var hold in remote.Hands)
                if(hold != null && !hold.Releasing && !hold.Away && !hold.Finger && hold.Actor == actor && hold.Zone == zone) return hold;
        // (GPose: the other actors' hands too - the part they hold is held the same whoever's targeted)
        if(Others.Count > 0)
            try {
                foreach(var set in Others.Values)
                    foreach(var hold in set)
                        if(hold != null && !hold.Releasing && !hold.Away && !hold.Finger && hold.Actor == actor && hold.Zone == zone) return hold;
            } catch(InvalidOperationException) { }   // (changed under us this frame: next frame)
        return null;
    }

    /// <summary>Lets go of the hands held by the mouse (test holds stay; locked hands stay unless <paramref name="locked"/>; a hand DPS's stay,
    /// they're let go of as it ends).</summary>
    internal void ReleaseHands(Acting acting, bool handLock, bool tests = false, bool locked = false) {
        if(handLock && !locked) return;
        foreach(var hold in acting.Hands)
            if(hold != null && (tests || !hold.Test) && (locked || (!hold.Titjob && !hold.Fondle))) {
                // (holding someone's hand: only the hold hands key / its window / let go of everything lets go of that)
                if(!locked && acting.Self is { } me && ZoneDef.All[hold.Zone].Kind == ZoneKind.Hand && hold.Actor != me.Address) continue;
                // (dragging someone by the tail: the same - /slappy tail, a click with that hand, or let go of everything)
                if(!locked && hold.TailDrag) continue;
                // (resting on them in a DPS: not the mouse's - DpsRestHands.cs)
                if(!locked && hold.DpsRest) continue;
                // (the other hand's slap on its way: that ends by itself. Let go of as it sets off it was dropped, and never landed)
                if(!locked && hold is { Slap: true, Strike.SlapHit: false }) continue;
                if(DpsHolds(hold)) continue;
                hold.LetGo(HandRelease.Mouse);
            }
    }

    // ---- a hand holding someone's, put aside while it grabs something (they still walk with you); taken again after
    private readonly HandHold?[] parkedHands = new HandHold?[2];
    internal void ForgetParked(int side) => parkedHands[side] = null;
}

/// <summary>Where a hand landed on the skin and how it slides from there. Kept by value so a GPose copy can move on its own.</summary>
internal struct HandSpot {
    public HandSpot() { }

    internal int ClickedVertex = -1;      // the skin point clicked: the hand lands there (breasts / butt)
    internal SkinCloud? ClickedCloud;

    internal Vector3 SpotLag, FacingFrom;  // moving to a new spot: what's left of the way from the old one (fading)
    internal Vector3 SpotLagSpeed;          // (the glide's own speed - it carries on from one landing to the next)
    internal Vector3 AnchorFacing;   // (the anchored skin's facing the last time it was clear - target's model space: SkinTrack.cs)

    internal int[]? Anchor;         // breasts / butt: the skin points the hand landed on / the skin round them

    internal SurfaceMesh? SurfMesh;       // resting on the skin: the surface it landed on (SkinSurfaceGame.cs AnchorSurface) - not the skin's Surface now: land again; null: on the points
    internal int SurfTri = -1;            // (...the triangle it's on and its corners' weights there, which way it faces against the
    internal string LandedHow = string.Empty;   // (dev, for the game checks - DebugHandAnchor: how it last landed, the flood before thinning, on a sheet,

    internal TouchPreset? Preset;         // resting on the skin: the hand shape for that area (from the example poses) - the spot's own
    internal Ape.HandWayChoice<(TouchPreset? Preset, int Side, bool Gate)> Way;   // ...the shape in use, and whether the hand carries its way
    internal Vector3 RoundWayWas;         // ...the way round a rounded part the fingers went last frame (zero: none yet)
    internal readonly TouchPreset? ShapeNow => Way.Started ? Way.Now.Preset : Preset;   // ...the fingers' own pose: kept while it's slid about
}

/// <summary>Where the hand grips the shaft and how it moves. Loose holds use the same point and direction.</summary>
internal struct ShaftGrip {
    public ShaftGrip() { }
    internal Vector3 ChainBase, ChainTip;
    internal Vector3 GripPointWorld, ShaftDirWorld;
    internal Vector3 RestDirWorld;                // the shaft's direction unbent (strokes are measured along it)
    internal Vector3 FingerReachWorld;    // (...where the knuckles go, the further of the two shapes (world) - the body bends to reach that, not the stroke's spot)
}

/// <summary>What the hand keeps as it wraps around an ear, a tail, a lock of hair or a throat.</summary>
internal struct LooseGrip {
    public LooseGrip() { }
    internal float SqueezeShown { get; set; }
}

/// <summary>One slap from the click to the arm coming home.</summary>
internal struct SlapRun {
    internal bool SlapHit { get; private set; }

    internal void Land() => SlapHit = true;
}

/// <summary>What the arm keeps between poses, including the arm and grasp shown to pairs.</summary>
internal struct ArmRun {
    public ArmRun() { }

    internal Vector3 SmoothFace, SmoothFingers;   // the hand's turn as eased (zero: not yet)
    internal float[] CurlGoal { get; private set; } = [float.NaN, float.NaN, float.NaN, float.NaN, float.NaN];   // (where each finger was last worked out to touch)
    internal float[] Curl { get; private set; } = new float[5];   // (the four fingers, then the thumb)   // each finger's smoothed curl (0 = the example pose, 1 = wrapped in)

    internal Vector3 Pole;                // which way the elbow bends (eased)
    internal PutPalm Put = new();         // (its arm from frame to frame, as APE places it: PosedArm.cs)
    internal float ElbowTwist;            // (the elbow swung round by its owner, degrees off where it goes by itself - HoldElbow.cs)
    internal float ElbowGoal = float.NaN; // (...on its way there: a pair's as last told, yours going back to by itself; NaN: it's there)
    internal ArmJoints Joints;            // (the arm as posed)
    internal Vector3 TargetWorld;         // where the palm was wanted (world) - reached or not...
    internal ToldArm? Told;               // ...that arm, as the pairs are told of it - or as a pair told of theirs (ArmTold.cs)
}

/// <summary>Where the ghost started and when its fingers last fitted the skin.</summary>
internal struct GhostRun {
    internal float PreviewStep;
    internal bool PreviewWrapNow;
}

/// <summary>Where the hand holds the part and how it was pulled before the hand went away.</summary>
internal struct HeldPart {
    public HeldPart() { }

    internal Vector3 SurfaceWorld, OutwardWorld, UpWorld;   // the part's spot, facing and its body's up
}

/// <summary>Live state of one hand's active hold, grip, slap, leash, or skin rest on a target actor and zone.</summary>
internal sealed class HandHold {
    internal HandSpot Spot = new();
    internal ShaftGrip Grip = new();
    internal LooseGrip Wrap = new();
    internal SlapRun Strike;
    internal ArmRun Arm = new();
    internal GhostRun Ghost;
    internal HeldPart Part = new();
    public int Side;                    // 0 = left hand, 1 = right hand
    public nint Actor;                  // whose part
    public int Zone;
    public float Weight;                // 0..1: blends in when grabbing, out when letting go
    public bool Releasing { get; private set; }

    // (only a hand that owned the pull lets that go too. A slap lands even if the arm was sent back early.)
    internal void LetGo(HandRelease why) {
        if(why is HandRelease.Unlocked or HandRelease.Refused or HandRelease.TailDragEnded or HandRelease.Lean)
            LetPartGo();
        Releasing = true;
        if(why is HandRelease.GrabEnded or HandRelease.DpsEnded or HandRelease.Replaced or HandRelease.LastHand)
            LetPartGo();
        else if(why == HandRelease.SlapLanded) Strike.Land();
        else if(why == HandRelease.Test) LetPartGo(squeezeOnly: true);
    }

    /// <summary>The part a hand held springs back (its pull let go).</summary>
    internal void LetPartGo(bool squeezeOnly = false) {
        if(!squeezeOnly && Slap) return;   // (a slap pulls nothing: held there, it's the other hand's)
        if(!bodies.TryGetValue(Actor, out var body) || body.Springs[Zone] is not { } spring) return;
        spring.LetGo(squeezeOnly);
    }

    public bool Test;                   // held from the Tuning window, not the mouse
    public bool Titjob;                 // on your own breast for a titjob (Tits.cs): only that ending lets go of it
    public bool Fondle;                 // on a pair of breasts for Grab Tits (GrabTits.cs): only that ending lets go of it
    private bool away;
    /// <summary>Held, but not posed: out of reach for now (takes hold again when back in reach), or it waits for a yes.</summary>
    public bool Away { get => away || Waits; set => away = value; }
    internal bool Waits { get; private set; }   // (on a pair's hand, and they haven't said yes: asked and sent, not shown - Consents.HandWaits)
    public bool Leash;                  // the hand holds a leash on them (/slappy leash: Leash.cs) - a fist, no reaching
    public bool TailDrag;               // the hand drags them by the tail (/slappy tail: TailDrag.cs) - held at its D bone, kept after the mouse
    public bool DpsRest;                // resting on the one you're in a DPS with (DpsRestHands.cs): the rebuilt arm or none
    public bool Slap;                   // a slap: in fast, the hit at the end of the swing, straight back out
    public bool Stroking;                // a hand DPS's (HandDps.cs): the shaft isn't stilled by it - it moves as animated and is tugged by the strokes
    public bool Loose;                  // an ear / the tail: GripPointWorld / ShaftDirWorld are where the hand holds it (not the penis's chain)
    public bool Finger;                 // a hand DPS on a pussy (HandDps.cs): fingering her - her DPS spot, no shaft (Zone stays the penis's)
}

internal static unsafe partial class Skeletons {
    internal static readonly string[] Fingers = { "hito", "naka", "kusu", "ko" };

    private static Func<(IGameObject? Actor, nint Puppet)> actingAs = null!;
    internal static void UseActing(Func<(IGameObject? Actor, nint Puppet)> read) => actingAs = read;

    /// <summary>You, your GPose copy or target, or the actor whose hands are in use.</summary>
    internal static IGameObject? SelfActor() {
        var (actor, puppet) = actingAs();
        return actor ?? Presence.You(puppet);
    }

    internal static bool SameBone(in hkQsTransformf a, in hkQsTransformf b) =>
        a.Translation.X == b.Translation.X && a.Translation.Y == b.Translation.Y && a.Translation.Z == b.Translation.Z &&
        a.Rotation.X == b.Rotation.X && a.Rotation.Y == b.Rotation.Y && a.Rotation.Z == b.Rotation.Z && a.Rotation.W == b.Rotation.W;
}

internal sealed partial class Keys {
    internal static string KeyLabel(VirtualKey key) {
        switch(key) {
            case 0: return "not set";
            case VirtualKey.MENU: return "Alt";
            case VirtualKey.CONTROL: return "Ctrl";
            case VirtualKey.SHIFT: return "Shift";
            case VirtualKey.SPACE: return "Space";
            case VirtualKey.RETURN: return "Enter";
            case VirtualKey.BACK: return "Backspace";
            case VirtualKey.TAB: return "Tab";
            case VirtualKey.ESCAPE: return "Esc";
            case VirtualKey.CAPITAL: return "Caps Lock";
            case VirtualKey.PRIOR: return "Page Up";
            case VirtualKey.NEXT: return "Page Down";
            case VirtualKey.END: return "End";
            case VirtualKey.HOME: return "Home";
            case VirtualKey.INSERT: return "Insert";
            case VirtualKey.DELETE: return "Delete";
            case VirtualKey.LEFT: return "Left";
            case VirtualKey.RIGHT: return "Right";
            case VirtualKey.UP: return "Up";
            case VirtualKey.DOWN: return "Down";
            case VirtualKey.XBUTTON1: return "Mouse 4";
            case VirtualKey.XBUTTON2: return "Mouse 5";
            case VirtualKey.MBUTTON: return "Middle Click";
            case VirtualKey.LBUTTON: return "Left Click";
            case VirtualKey.RBUTTON: return "Right Click";
            case VirtualKey.MULTIPLY: return "Numpad *";
            case VirtualKey.ADD: return "Numpad +";
            case VirtualKey.SUBTRACT: return "Numpad -";
            case VirtualKey.DECIMAL: return "Numpad .";
            case VirtualKey.DIVIDE: return "Numpad /";
        }
        var name = key.ToString();
        if(name.StartsWith("KEY_", StringComparison.Ordinal)) return name[4..];
        if(name.StartsWith("NUMPAD", StringComparison.Ordinal)) return "Numpad " + name[6..];
        // the punctuation keys (OEM_PERIOD, OEM_7...): the character on that key, as your keyboard layout has it
        if(name.StartsWith("OEM_", StringComparison.Ordinal)) {
            try {
                var character = MapVirtualKeyW((uint)key, 2) & 0x7FFFFFFF;   // (2: the key's unshifted character)
                if(character is > 32 and < 0xFFFF) return ((char)character).ToString().ToUpperInvariant();
            } catch { }
        }
        return name;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] internal static extern uint MapVirtualKeyW(uint code, uint mapType);
}

/// <summary>Manages toggleable hand grab modes: up/down group mirror and persistent hand lock.</summary>
internal sealed class HandModes(Settings config, Keys keys, Holds holds, Leans leans, Func<PeopleHands> touches, Action forgetHandPress) {
    // ---------------------------------------------------------------- hand lock

    private bool handLock;          // your hands stay where they hold, mouse or not, until the key is pressed again

    internal bool Locked => handLock;

    /// <summary>The hand lock key: on (the hands on something now stay), or off again (they let go).</summary>
    internal void UpdateHandLock() {
        var pressed = keys.Pressed(KeyList.HandLock);
        // (a press in combat stays used up, even if the key's still down when that ends)
        if((handLock || pressed) && (!config.Enabled || Conditions[Dalamud.Game.ClientState.Conditions.ConditionFlag.InCombat])) {
            if(handLock) Unlock();
            return;
        }
        if(!pressed) return;
        if(handLock) Unlock(); else handLock = true;
    }

    /// <summary>All of it's over with, nothing left to let go of.</summary>
    internal void Forget() => handLock = false;

    internal void LetGo() { if(handLock) Unlock(); }

    internal void Unlock() {
        handLock = false;
        leans.LetGo();
        touches().LetGo();
        foreach(var hold in holds.ActingNow.Hands) if(hold is { Test: false }) hold.LetPartGo();
        ReleaseHands(locked: true);
        forgetHandPress();
    }

    internal void ReleaseHands(bool tests = false, bool locked = false) => holds.ReleaseHands(holds.ActingNow, handLock, tests, locked);
}

// "Grab with hands": your own character reaches out and grabs the part with a hand - the arm bends to put the palm
// just off the surface, facing it, and the fingers curl. Out of reach, the normal mouse grab is used instead.
// Everything is done on your own bones after the game has posed you, like the jiggles.
internal sealed class LiveHands() {
    internal const float HandsOffBeyond = 25f;   // ...and further than this, not at all
}

/// <summary>Captures per-frame arm, palm, tube, and skin debug data and draws the hand debug overlay.</summary>
internal sealed class HandOverlay() {
    /// <summary>What a hand did last frame, for the debug overlay (world space).</summary>
    internal struct HandDebug {
        public bool Valid;
        public Vector3[]? DrawnHand;                // the hand's skin points as posed by us and drawn (Customize+ too), world
    }

    private readonly HandDebug[] handDebug = new HandDebug[2];
    internal HandDebug At(int side) => handDebug[side];
}

/// <summary>What the hands have posed so far this frame. The phone and the other arms start from there.</summary>
internal sealed class HandFrame(Scene scene, Dictionary<nint, BoneSet> posed,
    Func<Body, nint, int, hkQsTransformf, hkQsTransformf> StartLowered,
    Action<Body, nint, int, hkQsTransformf, hkQsTransformf, bool> RememberLowered) {
    private readonly Dictionary<nint, BoneSet> handsPosedNow = posed;
    private volatile bool selfTargeting;   // (you have someone targeted - from the game's update)

    internal bool SelfTargeting => selfTargeting;
    internal void NoteTarget(bool targeting) => selfTargeting = targeting;
    private readonly Stack<BoneSet> spare = new();   // (nobody's: used again, not one made anew for everybody every frame)
    internal void ClearPosed() {
        foreach(var bones in handsPosedNow.Values) { bones.Clear(); spare.Push(bones); }
        handsPosedNow.Clear();
    }

    internal BoneSet Claim(nint actor) {
        if(!handsPosedNow.TryGetValue(actor, out var bones)) handsPosedNow[actor] = bones = spare.TryPop(out var free) ? free : new BoneSet();
        return bones;
    }

    /// <summary>(Later in the frame than the hands) a bone's start: as the hands left it if they posed it this frame,
    /// else put back as the game had it.</summary>
    internal hkQsTransformf StartAfterHands(Body body, nint actor, int index, hkQsTransformf current) =>
        scene.Posed.Has(actor, index) ? current : StartLowered(body, actor, index, current);

    /// <summary>(Later in the frame than the hands) what was written on top of what: a bone the hands posed keeps the
    /// game's pose under it as the hands had it.</summary>
    internal void RememberAfterHands(Body body, nint actor, int index, hkQsTransformf start, hkQsTransformf result, bool touched) {
        if(scene.Posed.Has(actor, index)) {
            if(touched && body.Last.TryGetValue(index, out var handsHad) && handsHad.Valid)
                body.Last[index] = new Written { Valid = true, Base = handsHad.Base, Result = result };
            return;
        }
        RememberLowered(body, actor, index, start, result, touched);
    }
}
