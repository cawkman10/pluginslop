using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Dalamud.Interface.Windowing;
using GameCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace GrabbySlappy;

/// <summary>Where the holding hands go, for one carry - worked out once by the one who carries (the spots found on
/// the other's actual skin) and sent along, so nobody else has to: each spot by the joint of the body it's on, from
/// that joint in the joint's own turned axes (that body's own units), and which way the skin faces there.
/// 0, 1: the carrier's left / right hand, on the carried one. 2, 3: the carried one's left / right, on the carrier.</summary>
internal sealed class CarryFit {
    public int Kind = -1;
    public bool Near;          // (the joints: as solved the same size - else: as solved with the bigger carrier)
    public bool Snapped;       // (found on the skin - not just the pose's own spots)
    public float T;
    public nint Carrier, Carried;
    public long TriedAt;
    public Vector3 Turn;       // (...and turned: tipped forward/back, turned left/right, rolled - degrees, the carrier's axes, round their hips)
    public Vector3 Nudge;      // (the carried one moved off where the way of carrying has them: to the carrier's left, up, forward - metres; as the carrier set it)
    public readonly string[] Joint = { string.Empty, string.Empty, string.Empty, string.Empty };
    public readonly Vector3[] At = new Vector3[4], Out = new Vector3[4];
}

/// <summary>Published frame snapshot of one active carry between a carrier and carried actor for the bone poser.</summary>
internal readonly record struct CarryPair(nint Carrier, nint Carried, int Kind, float Weight, float T, float Size, bool Drag, Vector3 DragAt, Quaternion DragTurn, CarryFit? Fit);

// Carrying a pair: picked up once they've said yes, put down again (or, carried: getting down) the same way.
//   - The carried one's whole body is posed from the simulation's numbers (CarryData.cs) and hung on the carrier's chest (CarryPoser.cs): wherever their
//     character really stands, close by, doesn't show.
//   - The one who carries works out where the holding hands go, once, and sends it along with the carry.
//   - The carried one walks along: led to a spot of their own round the carrier (Leading.cs), a moment behind, and their keys don't move them.
// Each side sends whom it carries, how and in which place ("cys"), whose carrying it accepts ("cyk") and whom it just said no to ("cyn").
// Up to four at once. Never in a duty, PvP or GPose, and only pairs who said yes. The original's words, so the two go together.
internal sealed class Carrying(Settings config, Scene scene, Pairs pairs, PairRoster roster, CarryPoser poser, Consents consents) {
    /// <summary>One you carry, or have asked to.</summary>
    internal sealed class CarryOne {
        public nint Target;
        public string To = string.Empty;     // (their character's hash)
        public string Name = string.Empty;
        public int Kind, Slot;               // (Slot: their place round you)
        public double BackAt = -100;         // (when they were taken up, or last back after being gone)
        public bool WasOn, On;               // (WasOn: they'd said yes. Their yes gone again is them getting down)
        public double FarSince = -1, GoneSince = -1, AskedAt;
        public CarryFit? Fit;                // (where the holding hands go)
    }

    internal const int Most = 4;
    private const double Grace = 6;          // (s: gone, or their yes only missing, for a moment)
    private const float PickUpWithin = 2f, TooFar = 20f;
    private static readonly int[] FirstKind = { 0, 1, 3, 4 };   // (how each next one's carried to begin with: all four fit on one carrier, more or less)
    private readonly List<CarryOne> carries = new();
    private readonly List<CarryPoser.ActiveCarry> active = new();
    private readonly List<CarryPair> next = new();
    private nint carriedBy;
    private int carriedSlot;
    private bool saidBy;

    internal IReadOnlyList<CarryOne> Ones => carries;
    /// <summary>Anybody's at it, or still on their way out of it.</summary>
    internal bool Any => carries.Count > 0 || carriedBy != 0 || scene.Carries.Count > 0 || poser.Easing;
    /// <summary>...and they all stand there: nothing that needs its bones worked out in every frame.</summary>
    internal bool Rests => poser.Rests;
    internal bool Steady => poser.Steady;
    /// <summary>The pair who has you, agreed: you go where they go. 0: nobody.</summary>
    internal nint CarriedBy => carriedBy;
    internal int CarriedSlot => carriedSlot;
    internal bool CarryingNow { get { foreach(var c in carries) if(c.On) return true; return false; } }
    internal bool Waiting { get { foreach(var c in carries) if(!c.On) return true; return false; } }
    /// <summary>Whom, in a word or two.</summary>
    internal string? Who() => carriedBy != 0 ? "by " + CarrierName : carries.Count == 0 ? null : carries.Count > 1 ? $"{carries.Count} people" : carries[0].On ? carries[0].Name : "asked " + carries[0].Name;
    internal string CarrierName => carriedBy != 0 ? pairs.NameOf(carriedBy) : string.Empty;
    internal int CarriedKind { get { if(carriedBy != 0 && pairs.For(carriedBy) is { } by) foreach(var c in by.Carry.Carries) if(c.To == Presence.MyIdent()) return CarryPoser.KindShown(c.Kind); return -1; } }

    private CarryOne? Of(nint who) { foreach(var c in carries) if(c.Target == who) return c; return null; }
    /// <summary>Which place this one has with you. -1: you don't carry them.</summary>
    internal int SlotOf(nint who) => Of(who) is { On: true } one ? one.Slot : -1;
    internal bool ICarry(RemotePlayer remote) => remote.Owner != 0 && SlotOf(remote.Owner) >= 0;
    internal bool CarriesMe(RemotePlayer remote) => carriedBy != 0 && remote.Owner == carriedBy;

    /// <summary>Where each one's own character keeps, round the carrier: in front, front left, front right, behind.</summary>
    internal static float Angle(int slot) => slot switch { 1 => 1.05f, 2 => -1.05f, 3 => MathF.PI, _ => 0f };

    // ---------------------------------------------------------------- asked for

    private static void Say(string what) => Chat.Print("[Prim & Proper] " + what);

    /// <summary>Your target picked up (asked first), or put down if you have them. Carried yourself: you get down.</summary>
    internal void Toggle(int wantSlot = -1) {
        if(SelfActor() is not { } self) return;
        var who = Targets.Target is { } target && target.Address != self.Address ? target.Address : 0;
        if(who != 0 && Of(who) is { } held) { Stop(held, "put down."); return; }
        if(carriedBy != 0 && (who == carriedBy || who == 0 && carries.Count == 0)) { GetDown(); return; }
        if(who == 0) { if(carries.Count > 0) window.IsOpen = true; else Say("Target someone to carry first."); return; }
        if(Blocked(self.Address, who) is { } why) { Say(why); return; }
        var remote = pairs.For(who)!;
        var slot = 0;
        while(slot < Most - 1 && carries.Exists(c => c.Slot == slot)) slot++;
        if((uint)wantSlot < Most && !carries.Exists(c => c.Slot == wantSlot)) slot = wantSlot;
        var now = clock.Elapsed.TotalSeconds;
        var one = new CarryOne { Target = who, To = pairs.IdentOf(who), Name = pairs.NameOf(who), Slot = slot, BackAt = now, AskedAt = now, Kind = FirstKind[slot] };
        carries.Add(one);
        window.IsOpen = true;
        Say($"Asked to carry {one.Name}. Do it again on them to cancel.");
    }

    private unsafe string? Blocked(nint self, nint who) {
        if(!config.Enabled) return "The plugin is disabled.";
        if(NoFollowHere || Client.IsGPosing) return "Carrying isn't available in duties, PvP, or GPose.";
        if(carries.Count >= Most) return $"You're already carrying {Most} people. Put someone down first.";
        if(Mounted(self) || Mounted(who)) return "Can't carry while mounted.";
        if(PassedOut.Me) return "You're passed out.";
        if(pairs.For(who) is not { } remote || pairs.IdentOf(who).Length == 0) return "Only pairs can be carried.";
        if(Root(self, out var here, out _, out _) && Root(who, out var there, out _, out _) && Vector3.Distance(here, there) > PickUpWithin) return "Too far away. Move closer to pick them up.";
        if(remote.Carry.Has(Presence.MyIdent())) return $"{pairs.NameOf(who)} is asking to carry you. Answer that first.";
        var pose = Pose(who, out _);
        return pose == null || pose->Skeleton == null ? "Can't see them well enough to pick them up." : null;
    }

    internal void GetDown() {
        if(carriedBy == 0 || pairs.For(carriedBy) is not { } by) return;
        consents.EndCarry(by.Uid);
        Say("You got down. They can't pick you up again for 20 seconds.");
    }

    internal void Stop(CarryOne one, string why) {
        if(carries.Remove(one) && why.Length > 0) Say($"{one.Name}: {why}");
    }
    /// <summary>Everyone you carry put down.</summary>
    internal void StopAll(string why) {
        if(carries.Count == 0) return;
        carries.Clear();
        if(why.Length > 0) Say("Carrying: " + why);
    }
    /// <summary>(Let go of everything) whom you carry is put down, and you get down.</summary>
    internal void LetGo() {
        StopAll(string.Empty);
        foreach(var remote in pairs.All) if(remote.Carry.Has(Presence.MyIdent())) consents.EndCarry(remote.Uid);
    }
    internal void Clear() {
        carries.Clear();
        (carriedBy, saidBy) = (0, false);
        poser.ClearCarryPoses();
    }

    internal void Set(CarryOne one, int kind) { if(Array.IndexOf(CarryData.Order, kind) >= 0) one.Kind = kind; }
    /// <summary>The next way of carrying, for that one of yours or else the first.</summary>
    internal bool NextWay(CarryOne? one = null) {
        if(carries.Count == 0) { if(carriedBy != 0) Say("Only the person carrying you can change the pose."); return carriedBy != 0; }
        one ??= Targets.Target is { } target && Of(target.Address) is { } aimed ? aimed : carries[0];
        one.Kind = CarryData.Order[(Array.IndexOf(CarryData.Order, one.Kind) + 1) % CarryData.Order.Length];
        return true;
    }

    private Window window = null!;
    internal void ToggleWindow() {
        if(carries.Count == 0 && carriedBy == 0) { Say("You aren't carrying anyone. Target someone and use /proper carry."); return; }
        window.IsOpen = !window.IsOpen;
    }
    internal Window Shows(Window shown) => window = shown;

    // ---------------------------------------------------------------- the UI, every frame

    internal void Update() {
        if(carries.Count == 0 && carriedBy == 0 && scene.Carries.Count == 0 && !poser.Easing && !consents.CarryHeard && !AnyOfTheirs()) { if(window.IsOpen) window.IsOpen = false; return; }
        var now = clock.Elapsed.TotalSeconds;
        active.Clear(); next.Clear();
        if(SelfActor() is not { } self || Presence.MyIdent() is not { Length: > 0 } mine) { Clear(); return; }
        var off = !config.Enabled || NoFollowHere || Client.IsGPosing || BetweenAreas;
        Mine(self.Address, mine, off, now);
        var asking = Theirs(self.Address, mine, off);
        consents.KeepCarryOnce(mine);
        consents.AskCarry(asking);
        poser.EaseCarries(now, Math.Clamp(lastDt, .001f, .1f), active, next);
        foreach(var one in carries)
            if(!one.On) one.Fit = null;
            else if(poser.CarryFitUpdate(self.Address, one.Target, one.Kind, one.Fit) is { } fit) one.Fit = fit;
        if(next.Count > 1) next.Sort((a, b) => Depth(a).CompareTo(Depth(b)));
        scene.Publish(Carries.Of(scene.Carries, next));
        if(window.IsOpen && carries.Count == 0 && carriedBy == 0) window.IsOpen = false;

        // (someone carried who carries someone else: posed as carried first)
        int Depth(CarryPair pair) {
            var (depth, who) = (0, pair.Carrier);
            for(var n = 0; n < 4; n++) {
                var above = next.FindIndex(q => q.Carried == who);
                if(above < 0) break;
                (depth, who) = (depth + 1, next[above].Carrier);
            }
            return depth;
        }
    }

    private bool AnyOfTheirs() { foreach(var remote in pairs.All) if(remote.Carry.Carries.Count > 0) return true; return false; }

    private void Mine(nint self, string mine, bool off, double now) {
        if(carries.Count == 0) return;
        if(off || PassedOut.Me) { StopAll("everyone put down."); return; }
        for(var i = carries.Count - 1; i >= 0; i--) {
            var one = carries[i];
            one.On = false;
            // (gone for a moment, their clothes put on anew by a sync plugin, a dropped connection: waited for)
            if(!Presence.Has(one.Target) && pairs.ByIdent.TryGetValue(one.To, out var again) && again != 0) one.Target = again;
            if(!Presence.Has(one.Target) || pairs.For(one.Target) is not { } theirs) {
                if(one.GoneSince < 0) one.GoneSince = now;
                if(now - one.GoneSince > Grace) Stop(one, "gone, so the carry ended.");
                continue;
            }
            if(one.GoneSince >= 0) { one.GoneSince = -1; one.BackAt = now; }
            if(Mounted(self) || Mounted(one.Target)) { Stop(one, "mounted, so they're put down."); continue; }
            if(Root(self, out var here, out _, out _) && Root(one.Target, out var there, out _, out _) && Vector3.Distance(here, there) > TooFar) {
                if(one.FarSince < 0) one.FarSince = now;
                else if(now - one.FarSince > 2) { Stop(one, "too far apart, so the carry ended."); continue; }
            } else one.FarSince = -1;
            if(theirs.Carry.Accepts.Contains(mine) && !theirs.Carry.TailOnly.Contains(mine)) {
                if(!one.WasOn) Say($"{one.Name} accepted. You're carrying them ({CarryData.Names[one.Kind]}).");
                one.WasOn = one.On = true;
            } else if(theirs.Carry.Denies.Contains(mine)) Stop(one, one.WasOn ? "got down." : "declined.");
            else if(one.WasOn && now - one.BackAt >= Grace) Stop(one, "got down.");
            else if(!one.WasOn && now - one.AskedAt > 60) Stop(one, "didn't answer.");
        }
        foreach(var one in carries) if(one.On) active.Add(new(self, one.Target, one.Kind, one.Fit));
        active.Sort((a, b) => SlotOf(a.Carried).CompareTo(SlotOf(b.Carried)));   // (your arms hold the lowest-numbered one)
    }

    /// <summary>The pairs' own: each one's carrying you, if you said yes, or other pairs, if those did. Given back: who's asking you.</summary>
    private RemotePlayer? Theirs(nint self, string mine, bool off) {
        RemotePlayer? asking = null;
        nint by = 0;
        if(!off)
            foreach(var remote in pairs.All) {
                if(remote.Owner == 0) continue;
                foreach(var (to, kind, slot, fit) in remote.Carry.Carries) {
                    if(to == mine) {
                        if(Of(remote.Owner) != null || by != 0 || Mounted(self)) continue;   // (not both ways round, and by one at a time)
                        if(!consents.CarryAccepted(remote.Uid)) { if(consents.CarryCanAsk(remote.Uid, asking != null)) asking = remote; continue; }
                        (by, carriedSlot) = (remote.Owner, slot);
                        active.Add(new(remote.Owner, self, kind, fit));
                    } else if(pairs.ByIdent.TryGetValue(to, out var whom) && whom != 0 && pairs.For(whom) is { } other && other != remote && other.Owner != 0 &&
                              pairs.IdentOf(remote.Owner) is { Length: > 0 } from && other.Carry.Accepts.Contains(from) && !other.Carry.TailOnly.Contains(from))
                        active.Add(new(remote.Owner, other.Owner, kind, fit));
                }
            }
        carriedBy = by;
        if(by != 0 && !saidBy) { window.IsOpen = true; Say($"{pairs.NameOf(by)} is carrying you. Use /proper carry to get down."); }
        saidBy = by != 0;
        return asking;
    }

    // ---------------------------------------------------------------- what pairs are told, and tell

    internal string State() {
        if(carries.Count == 0 && !AnyOfTheirs()) return string.Empty;
        var text = new StringBuilder();
        var first = true;
        static string N(float v, int digits) => MathF.Round(v, digits).ToString(System.Globalization.CultureInfo.InvariantCulture);
        foreach(var c in carries) {
            text.Append(first ? ",\"cys\":[[\"" : ",[\"").Append(c.To).Append("\",").Append(c.Kind).Append(',').Append(c.Slot);
            if(c.Fit is { } fit && fit.Kind == c.Kind) {
                text.Append(",[").Append(fit.Near ? 1 : 0);
                for(var spot = 0; spot < 4; spot++)
                    foreach(var v in new[] { fit.At[spot], fit.Out[spot] }) text.Append(',').Append(N(v.X, 4)).Append(',').Append(N(v.Y, 4)).Append(',').Append(N(v.Z, 4));
                text.Append(",0,0,0]");
            }
            text.Append(']');
            first = false;
        }
        if(!first) text.Append(']');
        var mine = Presence.MyIdent();
        List<string>? yes = null, no = null, plain = null;
        foreach(var remote in pairs.All) {
            if(remote.Owner == 0 || !remote.Carry.Has(mine) || pairs.IdentOf(remote.Owner) is not { Length: > 0 } ident) continue;
            if(consents.CarryAccepted(remote.Uid) && Of(remote.Owner) == null) (yes ??= new()).Add(ident);
            else if(consents.CarryToldNo(remote.Uid)) (no ??= new()).Add(ident);
            // (the 18+ way: never said yes to, so the original too shows it as a bridal carry)
            foreach(var c in remote.Carry.Carries) if(c.To == mine && c.Kind == CarryData.NotHere) (plain ??= new()).Add(ident);
        }
        List(text, "cyk", yes); List(text, "cyc", yes); List(text, "cyb", plain); List(text, "cyn", no);
        return text.ToString();

        static void List(StringBuilder text, string word, List<string>? names) { if(names != null) text.Append(",\"").Append(word).Append("\":[\"").Append(string.Join("\",\"", names)).Append("\"]"); }
    }

    internal void Receive(RemotePlayer remote, JsonElement d) {
        var side = remote.Carry;
        side.Carries.Clear(); side.Accepts.Clear(); side.Denies.Clear(); side.TailOnly.Clear();
        if(d.Says("cys", out var list) && list.ValueKind == JsonValueKind.Array)
            foreach(var cy in list.EnumerateArray()) {
                if(side.Carries.Count >= Most) break;
                if(cy.ValueKind != JsonValueKind.Array || cy.GetArrayLength() is not (3 or 4) || cy[0].ValueKind != JsonValueKind.String || !cy[1].NumInt32(out var kind) || kind < 0 || kind >= CarryData.Poses.Length ||
                   !cy[2].NumInt32(out var slot) || cy[0].GetString() is not { Length: > 0 and <= 96 } to || side.Has(to)) continue;
                side.Carries.Add((to, kind, Math.Clamp(slot, 0, Most - 1), cy.GetArrayLength() == 4 ? Read(cy[3], kind) : null));
            }
        if(d.Says("cyr", out var turns) && turns.ValueKind == JsonValueKind.Array)
            foreach(var tr in turns.EnumerateArray()) {
                if(tr.ValueKind != JsonValueKind.Array || tr.GetArrayLength() != 4 || tr[0].ValueKind != JsonValueKind.String || Vec(tr, 1, 4) is not { } turn) continue;
                foreach(var one in side.Carries) if(one.Fit != null && tr[0].ValueEquals(one.To)) one.Fit.Turn = Vector3.Clamp(turn, new Vector3(-180f), new Vector3(180f));
            }
        Idents(d, "cyk", side.Accepts);
        Idents(d, "cyn", side.Denies);
        Idents(d, "cyd", side.TailOnly);

        static void Idents(JsonElement d, string name, HashSet<string> into) {
            if(!d.Says(name, out var list) || list.ValueKind != JsonValueKind.Array) return;
            foreach(var one in list.EnumerateArray()) if(one.ValueKind == JsonValueKind.String && one.GetString() is { Length: > 0 and <= 96 } ident && into.Count < 8) into.Add(ident);
        }
    }

    private static CarryFit? Read(JsonElement fitted, int kind) {
        if(kind == CarryData.NotHere || fitted.ValueKind != JsonValueKind.Array || fitted.GetArrayLength() is not (25 or 28)) return null;
        var numbers = fitted.GetArrayLength();
        Span<float> n = stackalloc float[28];
        for(var i = 0; i < numbers; i++) if(!fitted[i].NumSingle(out n[i]) || !float.IsFinite(n[i]) || MathF.Abs(n[i]) > 2f) return null;
        var fit = new CarryFit { Kind = kind, Near = n[0] > 0.5f, Snapped = true, Nudge = numbers == 28 ? new Vector3(n[25], n[26], n[27]) : default };
        for(var spot = 0; spot < 4; spot++) {
            fit.Joint[spot] = CarryPoser.CarryNominal(kind, spot, fit.Near, fit.Near ? 0f : 1f).Joint;
            fit.At[spot] = new Vector3(n[1 + spot * 6], n[2 + spot * 6], n[3 + spot * 6]);
            fit.Out[spot] = SafeNormal(new Vector3(n[4 + spot * 6], n[5 + spot * 6], n[6 + spot * 6]), Vector3.UnitZ);
        }
        return fit;
    }
}

/// <summary>Whom a pair carries, and whose carrying they take.</summary>
internal sealed class CarrySide {
    public readonly List<(string To, int Kind, int Slot, CarryFit? Fit)> Carries = new();
    public readonly HashSet<string> Accepts = new(), Denies = new(), TailOnly = new();   // (TailOnly: an original's yes to being dragged by the tail, no yes to this)
    public bool Has(string ident) { foreach(var c in Carries) if(c.To == ident) return true; return false; }
}
