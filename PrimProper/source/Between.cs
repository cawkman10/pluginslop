using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace GrabbySlappy;

/// <summary>What everybody's bones were worked out to be, carried on through the frames after it: working it out some thirty times a second is
/// enough, and by far the dearest of all we do. In between each bone of ours sits on its parent as it did, going on the way it was going, on
/// whatever the game's animation does meanwhile - what's held goes with the hand. Nothing knows of the frames in between: to all that poses, there are
/// none. Only while nothing needs every frame (<paramref name="may"/>).
/// <paramref name="swings"/>: a tail, an ear left to swing. <paramref name="goes"/>: two who have each other, on their way somewhere: each worked out as
/// often as the game poses them, or their hands come apart.
/// The frame's own thread, inside the bone update.</summary>
internal sealed unsafe class Between(Func<bool> may, Func<bool> swings, Func<bool> goes, Func<nint, bool> looseNow, Action<string, Exception> failed) {
    private const double Every = .030, Swinging = .023, Going = .0155;           // (s between two times it's worked out - with something swinging by itself all the while)
    private const float TurnsMost = .97f, GoesMost = .15f;         // (further than that from one time to the next: it didn't go there, it was put there)

    private struct Held { public int Bone, Parent; public Vector3 At, AtBy, AtWent; public Quaternion Turn, TurnBy, TurnWent; public Vector4 Scale; }

    private sealed class Take {
        public nint Owner, Pose, Skeleton;                         // (a character, or a model of ours)
        public bool Model, Mine;
        public int Partial, Count, Seen, Many, Had;
        public hkQsTransformf[] Game = [], Left = [];              // (all of them as the game had them; those of ours as they were drawn)
        public Held[] Now = [], Was = [];
        // (a model: where it is, and the limb it goes with)
        public Vector3 At, AtBy, LimbAt; public Quaternion LimbTurn; public float Size; public nint With; public int Limb; public bool Goes;
    }

    private static Between? taking;                                // (while it's all worked out)
    private readonly Dictionary<nint, Take> takes = new();
    private readonly Stack<Take> spare = new();
    private readonly List<nint> models = new(), gone = new();
    /// <summary>Somebody carried: their hips, on a bone of whoever carries them.</summary>
    private readonly record struct Hung(nint Who, int Bone, nint On, int OnBone, nint OnPose, nint OnSkeleton);
    private readonly List<Hung> hung = new();                      // (who's carried by someone carried comes after them)
    private readonly Dictionary<nint, nint> goesWith = new();      // (a model, and who has it)
    private long solvedAt, solvedBefore, lastAt;
    private int solve;
    private bool kept, broken, between;

    /// <summary>Off for good, or for a test.</summary>
    internal static bool Off { get; set; }
    /// <summary>This frame's bones were worked out, not carried on.</summary>
    internal static bool Solved { get; set; } = true;

    private static double Seconds(long from, long to) => (to - from) / (double)Stopwatch.Frequency;

    /// <summary>(As the bone update begins.) True: this frame's one in between.</summary>
    internal bool Plays() {
        var now = Stopwatch.GetTimestamp();
        var frame = Math.Clamp(Seconds(lastAt, now), 0, .1);
        lastAt = now;
        Solved = true;
        if(broken || Off || !kept || !may()) return false;
        // (the next one's nearer to when it's due than this one)
        if(Seconds(solvedAt, now) + frame / 2 >= (goes() ? Going : swings() ? Swinging : Every)) return false;
        Solved = false;
        return true;
    }

    // ---------------------------------------------------------------- worked out

    /// <summary>All that's posed from here on is taken down.</summary>
    internal void Begin() {
        kept = false;
        if(broken || Off || !may()) { if(takes.Count > 0) { try { Back(); } catch(Exception ex) { Breaks(ex); } Forget(); } return; }
        try { Back(); } catch(Exception ex) { Breaks(ex); return; }
        solve++;
        models.Clear();
        goesWith.Clear();
        hung.Clear();
        Anew();
        taking = this;
    }

    /// <summary>A pose's about to be changed: how the game has it.</summary>
    internal static void Touch(hkaPose* pose) {
        // (bone after bone of the same one, a good thousand times a frame: seen to already)
        if((nint)pose == seen || !OnBoneThread) return;
        BoneGuard.Touch(pose);
        taking?.Touched(pose);
        seen = (nint)pose;
    }
    private static nint seen;
    /// <summary>Another round: none of them's been seen in it.</summary>
    internal static void Anew() => seen = 0;
    /// <summary>A model of ours, asked for by its pose.</summary>
    internal static void Model(nint model) { if(taking is { } on && OnBoneThread && !on.models.Contains(model)) on.models.Add(model); }
    /// <summary>That model's held, or worn: it goes where they go.</summary>
    internal static void GoesWith(nint model, nint who) { if(taking is { } on && OnBoneThread) on.goesWith[model] = who; }

    /// <summary>(Both posed, or about to be) this bone of theirs goes where that one of the other's goes.</summary>
    internal static void Hangs(nint who, int bone, nint on, int onBone) {
        if(taking is not { } at || !OnBoneThread || bone < 0 || onBone < 0 || at.HangOf(who) != null || Pose(on, out _) is var pose && pose == null) return;
        at.hung.Add(new(who, bone, on, onBone, (nint)pose, (nint)pose->Skeleton));
    }
    private Hung? HangOf(nint who) { foreach(var one in hung) if(one.Who == who) return one; return null; }

    private void Touched(hkaPose* pose) {
        ref var take = ref CollectionsMarshal.GetValueRefOrAddDefault(takes, (nint)pose, out _);
        take ??= spare.Count > 0 ? spare.Pop() : new Take();
        if(take.Seen == solve) return;
        var count = pose->ModelPose.Length;
        if(count != take.Count || take.Pose != (nint)pose || take.Skeleton != (nint)pose->Skeleton || take.Seen != solve - 1)
            (take.Pose, take.Skeleton, take.Count, take.Many, take.Had, take.Owner) = ((nint)pose, (nint)pose->Skeleton, count, 0, 0, 0);
        take.Seen = solve;
        if(take.Game.Length < count) (take.Game, take.Left, take.Now, take.Was) = (new hkQsTransformf[count], new hkQsTransformf[count], new Held[count], new Held[count]);
        new ReadOnlySpan<hkQsTransformf>(pose->ModelPose.Data, count).CopyTo(take.Game);
    }

    /// <summary>All of it's posed: which bones that moved, and how each sits on its parent now.</summary>
    internal void End() {
        if(taking != this) return;
        taking = null;
        try {
            gone.Clear();
            foreach(var (pose, take) in takes) if(take.Seen != solve) gone.Add(pose);
            foreach(var pose in gone) if(takes.Remove(pose, out var take)) Rests(take);
            (solvedBefore, solvedAt) = (solvedAt, lastAt);
            var next = Seconds(solvedBefore, solvedAt) < .12;
            foreach(var take in takes.Values) take.Mine = false;
            foreach(var who in FirstTouch.Asked) Whose(who);
            foreach(var model in models) if(ModelPose(model, out var skeleton) is var pose && pose != null && takes.TryGetValue((nint)pose, out var take)) Stands(take, model, skeleton, next);
            var all = true;
            foreach(var take in takes.Values) {
                if(take.Mine) Differs(take, next, take is { Model: false, Partial: 0 } ? HangOf(take.Owner) : null);
                else { (take.Many, take.Had) = (0, 0); all &= Untouched(take); }   // (whose it is isn't known: it can't be looked at again)
            }
            kept = all;
        } catch(Exception ex) { Breaks(ex); }
    }

    private void Whose(nint who) {
        if(LooseModels.IsLooseBody(who) || Pose(who, out var skeleton) == null) return;
        for(var p = 0; p < skeleton->PartialSkeletonCount; p++)
            if(skeleton->PartialSkeletons[p].GetHavokPose(0) is var pose && pose != null && takes.TryGetValue((nint)pose, out var take))
                (take.Owner, take.Partial, take.Model, take.Mine) = (who, p, false, true);
    }

    private void Stands(Take take, nint model, Skeleton* skeleton, bool next) {
        var (had, at) = (take is { Model: true, Owner: var was } && was == model, (Vector3)skeleton->Transform.Position);
        take.AtBy = had && next && Vector3.Distance(at, take.At) < GoesMost ? at - take.At : default;
        (take.Owner, take.Partial, take.Model, take.Mine, take.At, take.Size) = (model, 0, true, true, at, ((Vector3)skeleton->Transform.Scale).X);
        take.Goes = false;
        if(!goesWith.TryGetValue(model, out var who) || Pose(who, out _) is var body && body == null) return;
        // (the limb it's nearest to: in a hand, on a head)
        var least = .6f;
        foreach(var limb in LimbsOf(body))
            if(WeaponFollow.WeaponLimbAt(who, body, limb, out var limbAt, out var limbTurn) && Vector3.Distance(limbAt, at) is var far && far < least)
                (least, take.With, take.Limb, take.LimbAt, take.LimbTurn, take.Goes) = (far, who, limb, limbAt, limbTurn, true);
    }

    private static readonly string[] Limbs = ["j_te_r", "j_te_l", "j_kao", "j_sebo_c", "j_kosi"];
    private static int[] LimbsOf(hkaPose* pose) {
        var rig = Skeletons.Of(pose);
        return rig.HoldingLimbs ??= Array.FindAll(Array.ConvertAll(Limbs, name => rig.Names.GetValueOrDefault(name, -1)), bone => bone >= 0);
    }

    private static void Differs(Take take, bool next, Hung? hangs) {
        (take.Now, take.Was, take.Had, take.Many) = (take.Was, take.Now, take.Many, 0);
        var pose = (hkaPose*)take.Pose;
        var model = pose->ModelPose.Data;
        var parents = pose->Skeleton->ParentIndices;
        var most = Math.Min(take.Count, parents.Length);
        fixed(hkQsTransformf* game = take.Game) {
            var hang = take.Partial > 0 ? HangsOn(take, out _) : -1;
            for(int i = 0, h = 0; i < most; i++) {
                if(new ReadOnlySpan<byte>(model + i, 48).SequenceEqual(new ReadOnlySpan<byte>(game + i, 48))) continue;
                ref var held = ref take.Now[take.Many++];
                (held.Bone, held.Parent, held.Scale, held.AtBy, held.TurnBy, held.AtWent, held.TurnWent) = (i, parents[i], *(Vector4*)&model[i].Scale, default, default, default, default);
                var (at, turn) = (*(Vector3*)&model[i].Translation, *(Quaternion*)&model[i].Rotation);
                if(hangs is { } by && by.Bone == i && Carrier(by, out var at_, out var turn_, out var scale_)) {
                    held.Parent = Carried;
                    var back = Quaternion.Conjugate(turn_);
                    (at, turn) = (Vector3.Transform(at * scale_ - at_, back), back * turn);
                } else if(!take.Model && On(take, model, held.Parent, hang, out var onAt, out var onTurn)) {
                    var back = Quaternion.Conjugate(onTurn);
                    (at, turn) = (Vector3.Transform(at - onAt, back), back * turn);
                }
                (held.At, held.Turn) = (at, turn);
                if(!next || take.Model) continue;
                while(h < take.Had && take.Was[h].Bone < i) h++;
                if(h >= take.Had || take.Was[h].Bone != i) continue;
                ref var was = ref take.Was[h];
                var alike = Quaternion.Dot(was.Turn, turn);
                if(MathF.Abs(alike) < TurnsMost || Vector3.DistanceSquared(was.At, at) > GoesMost * GoesMost) continue;
                (held.AtWent, held.TurnWent) = (at - was.At, alike < 0 ? turn + was.Turn : turn - was.Turn);
                // (on the way it was going already, and not much faster: a jump isn't carried on)
                held.AtBy = Goes(new(held.AtWent, 0), new(was.AtWent, 0)).AsVector3();
                held.TurnBy = Goes(held.TurnWent.AsVector4(), (alike < 0 ? -was.TurnWent : was.TurnWent).AsVector4()).AsQuaternion();
            }
        }
    }

    private const int Carried = -9;
    /// <summary>The bone they hang on, as it is beside their own feet: turned as they are, in the world's size.</summary>
    private static bool Carrier(in Hung by, out Vector3 at, out Quaternion turn, out Vector3 scale) {
        (at, turn, scale) = (default, Quaternion.Identity, Vector3.One);
        if(!Root(by.Who, out var own, out var ownTurn, out scale) || !(scale.X > 0 && scale.Y > 0 && scale.Z > 0) || !Root(by.On, out var their, out var theirTurn, out var theirScale)) return false;
        var pose = Pose(by.On, out _);
        // (redrawn since: not on the bone that has its number now)
        if(pose == null || (nint)pose != by.OnPose || (nint)pose->Skeleton != by.OnSkeleton || pose->ModelInSync == 0 || by.OnBone >= pose->ModelPose.Length) return false;
        var bone = pose->ModelPose.Data + by.OnBone;
        var back = Quaternion.Conjugate(ownTurn);
        (at, turn) = (Vector3.Transform(their + Vector3.Transform(*(Vector3*)&bone->Translation * theirScale, theirTurn) - own, back), Quaternion.Normalize(back * theirTurn * *(Quaternion*)&bone->Rotation));
        return float.IsFinite(at.X + at.Y + at.Z + turn.W);
    }

    private static Vector4 Goes(Vector4 now, Vector4 before) {
        var along = Vector4.Dot(now, before);
        return along <= 0 ? default : now * MathF.Min(1, 1.7f * along / now.LengthSquared());
    }

    private static bool Untouched(Take take) =>
        new ReadOnlySpan<byte>(((hkaPose*)take.Pose)->ModelPose.Data, take.Count * 48).SequenceEqual(MemoryMarshal.AsBytes(take.Game.AsSpan(0, take.Count)));

    // (another part's first bones hang on one of the body's)
    private static int HangsOn(Take take, out hkaPose* body) {
        body = Pose(take.Owner, out var skeleton);
        if(body == null || take.Partial >= skeleton->PartialSkeletonCount) return -1;
        int on = skeleton->PartialSkeletons[take.Partial].ConnectedParentBoneIndex;
        return on >= 0 && on < body->ModelPose.Length ? on : -1;
    }

    private static bool On(Take take, hkQsTransformf* model, int parent, int hang, out Vector3 at, out Quaternion turn) {
        (at, turn) = (default, Quaternion.Identity);
        hkQsTransformf* on = null;
        if(parent >= 0 && parent < take.Count) on = model + parent;
        else if(hang >= 0 && Pose(take.Owner, out _) is var body && body != null) on = body->ModelPose.Data + hang;
        if(on == null) return false;
        (at, turn) = (*(Vector3*)&on->Translation, *(Quaternion*)&on->Rotation);
        return true;
    }

    // ---------------------------------------------------------------- carried on

    /// <summary>One in between: as they were, on the game's pose as it is now.</summary>
    internal void Play() {
        between = true;
        try {
            var gap = Seconds(solvedBefore, solvedAt);
            var on = gap is > .001 and < .12 ? (float)Math.Clamp(Seconds(solvedAt, lastAt) / gap, 0, 1) : 0;
            // (the body first: what hangs on it goes by where that is)
            foreach(var take in takes.Values) if(take is { Model: false, Partial: 0, Many: > 0 } && (hung.Count == 0 || HangOf(take.Owner) == null)) Put(take, on);
            foreach(var one in hung) foreach(var take in takes.Values) if(take is { Model: false, Partial: 0, Many: > 0 } && take.Owner == one.Who) Put(take, on, one);
            foreach(var take in takes.Values) if(take is { Model: false, Partial: > 0, Many: > 0 }) Put(take, on);
            foreach(var take in takes.Values) if(take is { Model: true, Many: > 0 }) PutModel(take, on);
        } catch(Exception ex) { Breaks(ex); }
    }

    /// <summary>Its pose, if it's still the one it was.</summary>
    private static hkaPose* Now(Take take) {
        if(Pose(take.Owner, out var skeleton) == null || take.Partial >= skeleton->PartialSkeletonCount) return null;
        var pose = skeleton->PartialSkeletons[take.Partial].GetHavokPose(0);
        return pose == (hkaPose*)take.Pose && pose->Skeleton == (hkaSkeleton*)take.Skeleton && pose->ModelPose.Length == take.Count && pose->ModelInSync != 0 ? pose : null;
    }

    private static void Put(Take take, float on, Hung? hangs = null) {
        var pose = Now(take);
        if(pose == null) return;
        var model = pose->ModelPose.Data;
        if(AsDrawn(take, model)) GameAgain(take, pose);            // (the game hasn't posed it since: from where it had it)
        else for(var i = 0; i < take.Many; i++) take.Game[take.Now[i].Bone] = model[take.Now[i].Bone];
        var hang = take.Partial > 0 ? HangsOn(take, out _) : -1;
        foreach(ref var held in take.Now.AsSpan(0, take.Many)) {
            var (at, turn) = (held.At + held.AtBy * on, Quaternion.Normalize(held.Turn + held.TurnBy * on));
            if(held.Parent == Carried) {
                if(hangs is not { } by || !Carrier(by, out var at_, out var turn_, out var scale_)) continue;
                (at, turn) = ((at_ + Vector3.Transform(at, turn_)) / scale_, turn_ * turn);
            } else if(On(take, model, held.Parent, hang, out var onAt, out var onTurn)) (at, turn) = (onAt + Vector3.Transform(at, onTurn), onTurn * turn);
            if(!float.IsFinite(at.X + at.Y + at.Z + turn.W)) continue;
            var bone = BoneAt(pose, held.Bone, hkaPose.PropagateOrNot.DontPropagate);
            if(bone == null) continue;
            *(Vector3*)&bone->Translation = at;
            *(Quaternion*)&bone->Rotation = turn;
            *(Vector4*)&bone->Scale = held.Scale;
        }
    }

    private void PutModel(Take take, float on) {
        // (taken away, hidden since: not ours to put anywhere)
        if(!looseNow(take.Owner)) return;
        var pose = ModelPose(take.Owner, out var skeleton);
        if(pose != (hkaPose*)take.Pose || pose->Skeleton != (hkaSkeleton*)take.Skeleton || pose->ModelPose.Length != take.Count || pose->ModelInSync == 0) return;
        var (at, by) = (take.At + take.AtBy * on, Quaternion.Identity);
        if(take.Goes) {
            var body = Pose(take.With, out _);
            if(body == null || !WeaponFollow.WeaponLimbAt(take.With, body, take.Limb, out var limbAt, out var limbTurn)) return;
            by = Quaternion.Normalize(limbTurn * Quaternion.Conjugate(take.LimbTurn));
            at = limbAt + Vector3.Transform(take.At - take.LimbAt, by);
        }
        if(!float.IsFinite(at.X + at.Y + at.Z + by.W)) return;
        LooseModels.PlaceModel(take.Owner, skeleton, at, take.Size);
        foreach(ref var held in take.Now.AsSpan(0, take.Many)) {
            var bone = BoneAt(pose, held.Bone, hkaPose.PropagateOrNot.DontPropagate);
            if(bone == null) continue;
            *(Vector3*)&bone->Translation = take.Goes ? Vector3.Transform(held.At, by) : held.At;
            *(Quaternion*)&bone->Rotation = take.Goes ? by * held.Turn : held.Turn;
            *(Vector4*)&bone->Scale = held.Scale;
        }
    }

    // ---------------------------------------------------------------- as it was drawn

    /// <summary>(Once the frame's rendered, other plugins' part of it too) how ours are drawn: to tell, the next frame, whether the game's posed them since.</summary>
    internal void Drawn() {
        if(!kept) return;
        try {
            foreach(var take in takes.Values) {
                if(take.Model || take.Many == 0 || Now(take) is var pose && pose == null) continue;
                for(var i = 0; i < take.Many; i++) take.Left[i] = pose->ModelPose.Data[take.Now[i].Bone];
            }
        } catch(Exception ex) { Breaks(ex); }
    }

    private static bool AsDrawn(Take take, hkQsTransformf* model) {
        for(var i = 0; i < take.Many; i++)
            if(!new ReadOnlySpan<byte>(model + take.Now[i].Bone, 48).SequenceEqual(MemoryMarshal.AsBytes(take.Left.AsSpan(i, 1)))) return false;
        return true;
    }

    private static void GameAgain(Take take, hkaPose* pose) {
        for(var i = 0; i < take.Many; i++) {
            var bone = BoneAt(pose, take.Now[i].Bone, hkaPose.PropagateOrNot.DontPropagate);
            if(bone != null) *bone = take.Game[take.Now[i].Bone];
        }
        BoneGuard.Had(pose);
    }

    /// <summary>(Before it's worked out anew) whoever the game hasn't posed since one of the frames in between: back to how it had them. What was written then
    /// isn't what those who pose them remember.</summary>
    private void Back() {
        if(!between) return;
        between = false;
        foreach(var take in takes.Values)
            if(take is { Model: false, Many: > 0 } && Now(take) is var pose && pose != null && AsDrawn(take, pose->ModelPose.Data)) GameAgain(take, pose);
    }

    private void Rests(Take take) { (take.Many, take.Had, take.Seen, take.Owner, take.Pose) = (0, 0, 0, 0, 0); if(spare.Count < 32) spare.Push(take); }

    /// <summary>Nothing's kept of anybody.</summary>
    internal void Forget() {
        foreach(var take in takes.Values) Rests(take);
        takes.Clear();
        (kept, taking) = (false, null);
    }

    private void Breaks(Exception ex) {
        broken = true;
        Forget();
        failed("carrying poses on between frames", ex);
    }
}

internal sealed partial class Rig {
    internal int[]? HoldingLimbs;
}
