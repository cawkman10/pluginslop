using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;
using Ape;
using SolvedArm = Ape.ArmPose;
using ArmPath = Ape.ArmWay;

namespace GrabbySlappy;

// The rebuilt arm (APE's docs/arm.md): a hand of yours lying on skin, a breast or the butt, your own or someone else's, held by an arm a
// person could make and that stays out of both bodies - or none, and the arm is left as animated. Everything else goes the plain way: the hand
// put where it holds, the arm to it placed by APE from the skeleton alone (Hands.cs, PosedArm.cs).
//  - only your own hands are worked out, a pair's arms are told by them (ArmTold.cs): what it costs doesn't grow with a crowd;
//  - that's done in the background, a frame behind (ArmWork): a search is milliseconds, which your frames don't wait for;
//  - a body as APE wants it is made in the background, once per surface and skeleton: yours, and those you hold or
//    rest the mouse on (UpdateArmBody). A hand on your own skin minds you alone, one on somebody else the two of you;
//  - it gets there, and back, round your body (APE's ArmWay), not blended joint by joint through it, and is drawn without a jerk (ArmFlow);
//  - dragged, it stays on you: along the edge of where an arm can go, or stopped there (APE's ArmSlide). To a place
//    it can't slide to, and to a new click while it's on its way back, it goes over straight from where it is;
//  - no arm for a spot as you stand, on someone or on your own hips and legs: your upper body turns and leans to where there's one,
//    as little as it takes (APE's ArmLean, looked for in the background; "Turn toward target" off: it doesn't), the arm going
//    there along with it (ArmHand.Ahead), and back on letting go;
//  - nor one from any lean: the hand reaches out for it with its fingertips, and you lean so that they get there (ArmHand.Tips);
//  - failing that too, the nearest skin an arm holds (ArmHand.Wide): within 25 cm;
//  - it's worked out on the body as drawn: Customize+'s changes put on first, and taken off again for what's written.
internal sealed partial class Arms() {
    /// <summary>A bone's turn and place, without its size.</summary>
    private readonly record struct Placed(Vector3 At, Quaternion Turn) {
    }

    /// <summary>A body for the arms: its mesh and bones, and this frame's pose of them. Its key never changes; the pose
    /// is the bone update's alone.</summary>
    private sealed class ArmBody {
        public Placed[]? Put;                              // (the arm as it's put on the bones, WriteArmBones)
        public Placed[]? Now, Drawn;                       // (...an arm's bones and the one it hangs from, as in Model and as last drawn: each is a parent of the next, so worked out once)
        public SurfaceMesh? Mesh;                          // (none: someone whose arms are told - ArmTold.cs)
        public required Rig Rig;                           // (the skeleton it was made from)
        public required int Main;                          // (the main skeleton's bones come first...)
        public required (int Part, int Index)[] Others;    // (...then the ones of the face, hair and tail the skin follows)
        public required BodyData Data;
        public required ArmRig[] Rigs;                     // left, right
        public required Matrix4x4[] Rest, Model;           // (Model: as drawn, its own model space)
        public required Placed[] Own;                      // the arms' bones against their parents, as we have them
        public required Quaternion[] Change;               // ...and Customize+'s turn on each
        public required int[] Hung;                        // which of the main ones the others go with (the head, the hips) - -1: a main one
        public required Spine Spine;                       // to put a lean on Model, and take it off again
        public long UsedAt;
    }

    /// <summary>What an arm of yours has to keep out of: you, and the one whose skin the hand's on, if that's not you. All in
    /// metres round your root, turned as you are.</summary>
    private sealed class ArmScene(ArmBody mine, nint on, ArmBody? theirs) {
        public readonly ArmBody Mine = mine;
        public readonly nint On = on;                      // whose skin (your own: yours)
        public readonly ArmBody? Theirs = theirs;
        public readonly ClearanceFrame Frame = new(new BodySnapshot(theirs == null ? [Resting(0, mine)] : [Resting(0, mine), Resting(1, theirs)]));
        private PointSurface? surface;
        public PointSurface Surface => surface ??= new(Frame.Snapshot);
        /// <summary>...made now, unless that's been stopped: it throws then. (Not halfway through: APE has no way to be stopped in there, and what it laid out it keeps for the next time)</summary>
        public void MakeSurface(CancellationToken stop) { stop.ThrowIfCancellationRequested(); surface = new(Frame.Snapshot); }
        /// <summary>How your upper body has to go for a hand to reach them, or your own legs (null: not made). Has poses of its own, for the background.</summary>
        public ArmLean? Lean;
        public void MakeLean() => Lean = new(Frame.Snapshot, Mine.Rigs);

        private static BodyPose Resting(int actor, ArmBody body) => new(actor, body.Data, body.Rest, Vector3.One, Matrix4x4.Identity);
    }

    /// <summary>A hand's arm as it's shown, yours or a pair's (ArmTold.cs): on its way there or back, over from another one, or where it's held.</summary>
    private abstract class ArmMoves {
    }

    /// <summary>One hand of yours on this path. All of it is the bone update's.</summary>
    private sealed class ArmHand : ArmMoves {
    }

    /// <summary>Your upper body turned and leant to where an arm can hold someone, and the lean that's looked for.</summary>
    private sealed class ArmTrunk : TrunkWay {
        public ArmHand? For; // whose hand it's looked for (for what: its Leant)
    }

    private readonly ConcurrentDictionary<nint, ArmBody> armBodies = ByAddress.Shared<ArmBody>();
    private readonly ConcurrentDictionary<nint, ArmScene> armScenes = ByAddress.Shared<ArmScene>();   // (by whose skin the hand's on)
    private readonly Dictionary<nint, (SurfaceMesh? Mesh, Rig Rig)> armBodiesAsked = ByAddress.Map<(SurfaceMesh? Mesh, Rig Rig)>();
    private readonly Dictionary<nint, (ArmBody Mine, ArmBody Theirs)> armScenesAsked = ByAddress.Map<(ArmBody Mine, ArmBody Theirs)>();
    private Task? armMaking;   // (one thing at a time)
    private static bool armWarm;
    private volatile bool armAwaited;      // the skin or surface of a body a hand needs is still being made
    private const long ArmBodyIdle = SkinLibrary.SurfaceIdle;   // ms: dropped when not asked for so long; the mouse was on them so lately (ArmPointIdle)
    private const int ArmBodiesKept = SkinLibrary.SurfacesKept;   // others' at once: about 80 MB
    private int armHandsFrame;             // the last frame an arm was worked out in
    private readonly ArmHand?[] armHands = new ArmHand?[2];
    internal static readonly string[] TwistJoints = { "j_sebo_a", "j_sebo_b", "j_sebo_c" };
    private readonly ArmTrunk armTrunk = new();
    private const float ArmFar = 0.25f;   // m round a spot no arm holds in which another's looked for: while leaning may still get there; else. Further off it's another grab than the one that was clicked
    private const int ArmWayQueries = 250, ArmWayFrames = 10;   // the way looked for: questions a frame, and frames at most: the hand stands still for it. In the background: all in one go

    /// <summary>UI thread: prepares your body on demand, and those you hold or rest the mouse on - so
    /// they're there when you click. Not everyone the mouse passes: in a crowd that was a body after the other.</summary>
    /// <param name="me">You - 0: nobody's now.</param>
    /// <param name="pointed">Who the mouse is on, or was a moment ago.</param>
    /// <param name="grabKeys">The grab keys are held: without them the mouse asks for nobody, and what's being made for it alone is stopped.</param>
    /// <param name="hand">A hand is still in use, even on yourself where nobody else is wanted.</param>
    internal void UpdateArmBodies(nint me, ArmDemand demand, nint pointed, bool grabKeys, bool hand) {
        if(armHandsFrame < renderFrame - 60) DropArmHands();
        var now = Environment.TickCount64; var wanted = demand.Wanted; var used = me != 0 && (hand || wanted.Count != 0);
        demand.Points(pointed, grabKeys, now);
        // (asked for even while a scene is being made: the second hand has its surface without waiting for the first)
        if(used || me != 0 && grabKeys) {
            RequestSkin(me); RequestSurface(me);
            foreach(var (who, skin) in wanted) if(skin) { RequestSkin(who); RequestSurface(who); }
        }
        // (a hand waits for these, not for what the mouse is only on. One with a surface to work on goes first: a missing skin can take seconds)
        var (awaited, waits) = (used && Coming(me), false);
        foreach(var (who, _) in wanted) { awaited |= used && Coming(who); waits |= Skin(who)?.Surface != null && !ArmReadyFor(me, who); }
        armAwaited = awaited;
        if(armMaking is { IsCompleted: false }) { demand.Stops(now, waits); return; }
        if(demand.Ends() is not 0 and var stopped) armScenesAsked.Remove(stopped);
        if(me == 0) return;
        if((used || grabKeys) && PrepareArm(me, me)) return;
        foreach(var (who, _) in wanted) if(PrepareArm(me, who)) return;
        if(!waits && demand.Rests(me, now) is not 0 and var rests && PrepareArm(me, rests, demand)) return;
        nint oldest = 0;
        var others = 0;
        foreach(var (who, body) in armBodies) {
            if(who == me) continue;
            others++;
            if(oldest == 0 || body.UsedAt < armBodies[oldest].UsedAt) oldest = who;
        }
        if(oldest == 0 || others <= ArmBodiesKept && now - armBodies[oldest].UsedAt < ArmBodyIdle) return;
        armBodies.TryRemove(oldest, out _); armScenes.TryRemove(oldest, out _); armBodiesAsked.Remove(oldest); armScenesAsked.Remove(oldest);
        static bool Coming(nint who) => SkinBeingRead(who) || Skin(who) is { SurfaceBuilding: true };
    }

    /// <summary>The hands' last arms let go: they'd keep the bodies they were on.</summary>
    private void DropArmHands() {
        armHands[0] = armHands[1] = null;
        armTrunk.For = null;
    }

    /// <summary>Starts making what's missing for a hand of yours on this character: their body, then the two of you
    /// together. False: nothing to do, or not yet.</summary>
    /// <param name="demand">No hand's on them yet, only the mouse: it can be stopped.</param>
    private unsafe bool PrepareArm(nint me, nint who, ArmDemand? demand = null) {
        if(Skin(who) is not { } cloud || cloud.Surface is not { } mesh || !Presence.Has(who) || (who != me && LalaOnly(who))) return false;
        var pose = Pose(who, out var skeleton);
        if(pose == null) return false;
        var main = pose->Skeleton->Bones.Length;
        var rig = Skeletons.Of(pose);
        var key = (mesh, rig);
        if(armBodiesAsked.TryGetValue(who, out var asked) && key == asked) {
            if(!armBodies.TryGetValue(who, out var theirs) || !armBodies.TryGetValue(me, out var mine)) return false;
            theirs.UsedAt = Environment.TickCount64;
            if(armScenesAsked.TryGetValue(who, out var pair) && pair == (mine, theirs)) return false;
            armScenesAsked[who] = (mine, theirs);
            var (ahead, till) = (demand != null, demand?.Begins(who) ?? Background.Stopping);
            armMaking = Background.Run("arm bodies", stopping => {
                var started = Stopwatch.GetTimestamp();
                try {
                    var scene = new ArmScene(mine, who, who == me ? null : theirs);
                    scene.MakeSurface(till);
                    till.ThrowIfCancellationRequested();
                    var surfaceDone = Stopwatch.GetTimestamp();
                    scene.Surface.Rebind([new(0, 0, 1), new(0, 0, 2), new(0, 0, BodyData.Shaft)]);   // (room for both arms and the shaft before the bone update)
                    scene.MakeLean();
                    till.ThrowIfCancellationRequested();
                    var leanDone = Stopwatch.GetTimestamp();
                    try { if(who == me && !armWarm) WarmArm(scene, stopping); } catch(Exception ex) { Log.Warning(ex, "[arm] couldn't warm up"); }
                    armScenes[who] = scene;
                    Log.Event("arm", $"self {who == me}, ahead {ahead}, surface {Stopwatch.GetElapsedTime(started, surfaceDone).TotalMilliseconds:0} ms, bind and lean {Stopwatch.GetElapsedTime(surfaceDone, leanDone).TotalMilliseconds:0} ms, practice {Stopwatch.GetElapsedTime(leanDone).TotalMilliseconds:0} ms");
                } catch(OperationCanceledException) {   // (the mouse left them, or it's unloading)
                    Log.Event("arm", $"ahead {ahead}, cancelled after {Stopwatch.GetElapsedTime(started).TotalMilliseconds:0} ms");
                } catch(Exception ex) { Log.Warning(ex, "[arm] couldn't put the bodies together"); }
            });
            return true;
        }
        armBodiesAsked[who] = key;

        BonesOf(pose, main, out var names, out var parents);
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        for(var i = 0; i < main; i++) index.TryAdd(names[i], i);
        var others = new List<(int Part, int Index)>();
        for(var part = 1; part < skeleton->PartialSkeletonCount; part++) {
            var other = skeleton->PartialSkeletons[part].GetHavokPose(0);
            if(other == null || other->Skeleton == null || other->Skeleton->Bones.Length > 4096) continue;
            for(var i = 0; i < other->Skeleton->Bones.Length; i++) {
                if(other->Skeleton->Bones[i].Name.String is not { Length: > 0 } name || !cloud.BoneNames.Contains(name) || !index.TryAdd(name, names.Count)) continue;
                names.Add(name);
                parents.Add(-1);
                others.Add((part, i));
            }
        }
        var rest = new Matrix4x4[names.Count];
        for(var i = 0; i < rest.Length; i++)
            rest[i] = cloud.Rest.TryGetValue(names[i], out var r) ? ToMatrix(r.At, r.Turn, r.Scale) : Matrix4x4.Identity;
        var slots = new int[cloud.BoneNames.Count];
        for(var s = 0; s < slots.Length; s++) slots[s] = index.TryGetValue(cloud.BoneNames[s], out var b) ? b : -1;
        armMaking = Background.Run("arm body", _ => {
            try {
                var clock = Stopwatch.StartNew();
                var made = MakeArmBody(mesh, rig, main, others.ToArray(), names, parents, rest, slots);
                made.UsedAt = Environment.TickCount64;
                armBodies[who] = made;
                Log.Information($"[arm] {(who == me ? "your" : "their")} body prepared in {clock.Elapsed.TotalSeconds:0.00} s: {mesh.TriCount} triangles, {names.Count} bones");
            } catch(Exception ex) { Log.Warning(ex, $"[arm] couldn't prepare {(who == me ? "your" : "their")} body"); }
        });
        return true;
    }

    /// <summary>The belly taken hold of once on the body at rest, for nobody to see: left to
    /// your first click, it would stand still for a tenth of a second.</summary>
    private static void WarmArm(ArmScene scene, CancellationToken stopping) {
        armWarm = true;
        // The first self scene exercises the solver on this worker before a hand uses it.
        if(stopping.IsCancellationRequested) return;
        var mine = scene.Mine;
        Vector3 hips = default;
        for(var b = 0; b < mine.Main; b++) if(mine.Data.Bones[b].Name == "j_kosi") hips = mine.Rest[b].Translation;
        var belly = hips;
        foreach(var v in mine.Mesh!.Rest) if(v.Z > belly.Z && MathF.Abs(v.X) < 0.05f && MathF.Abs(v.Y - hips.Y) < 0.1f) belly = v;
        var (rig, model, metres) = (mine.Rigs[0], (Matrix4x4[])mine.Rest.Clone(), Matrix4x4.Identity);
        var frame = rig.Read(model, metres);
        if(!frame.IsValid || !scene.Frame.Bind([new(0, model, Vector3.One, metres)], -1)) return;
        Part[] own = [new(0, 0, 1)];
        scene.Surface.Rebind(own);
        var slide = new ArmSlide(rig) { Reach = ArmFar };
        for(var n = 0; n < 60; n++) {
            if(stopping.IsCancellationRequested) return;
            slide.Update(frame, new(belly + new Vector3(0, n * 0.001f, 0), Vector3.UnitZ, Vector3.UnitX), scene.Surface, own, 1 / 60f);
        }
        if(slide.Solver.State != ArmState.Held) return;
        var (way, flow, arm) = (new ArmPath(rig), new ArmFlow(rig), slide.Laid(frame).On(rig, frame, scene.Surface, out _, out _));
        ArmFlow.Straight(rig, frame, arm, arm, scene.Surface, own);
        for(var n = 0; n < ArmWayFrames; n++) {
            if(stopping.IsCancellationRequested) return;
            way.Find(frame, model, metres, arm, scene.Surface, own, ArmWayQueries);
        }
        way.Take(frame, model, metres, arm);
        var share = 0f;
        for(var n = 0; n < 10; n++) way.Write(share = way.Go(share, 1, 1 / 60f, frame, model, metres, arm), frame, arm, (Matrix4x4[])mine.Rest.Clone(), metres, flow, 1 / 60f);
        Log.Debug("[arm] warmed up");
    }

    internal static unsafe void BonesOf(hkaPose* pose, int main, out List<string> names, out List<int> parents) {
        (names, parents) = (new(main), new(main));
        for(var i = 0; i < main; i++) {
            names.Add(pose->Skeleton->Bones[i].Name.String ?? string.Empty);
            parents.Add(i < pose->Skeleton->ParentIndices.Length ? pose->Skeleton->ParentIndices[i] : -1);
        }
    }

    private static ArmBody MakeArmBody(SurfaceMesh mesh, Rig rig, int main, (int Part, int Index)[] others, List<string> names, List<int> parents, Matrix4x4[] rest, int[] slots) {
        var bones = new Bone[names.Count];
        for(var b = 0; b < bones.Length; b++) bones[b] = new(names[b], parents[b], rest[b]);
        var weights = new Influence[mesh.Rest.Length][];
        var known = new bool[weights.Length];
        var tail = names.ConvertAll(n => n.Contains("sippo", StringComparison.Ordinal));
        var onTail = new bool[weights.Length];
        var some = new List<Influence>();
        for(var v = 0; v < weights.Length; v++) {
            some.Clear();
            int total = 0, tails = 0;
            for(var k = v * SurfaceMesh.Slots; k < (v + 1) * SurfaceMesh.Slots; k++) {
                if(mesh.Weights[k] == 0 || mesh.Bones[k] >= slots.Length || slots[mesh.Bones[k]] < 0) continue;
                some.Add(new(slots[mesh.Bones[k]], mesh.Weights[k]));
                total += mesh.Weights[k];
                if(tail[slots[mesh.Bones[k]]]) tails += mesh.Weights[k];
            }
            onTail[v] = tails * 2 > total;
            known[v] = total > 2.55f;   // (as SurfaceVertexNow has it)
            weights[v] = known[v] ? some.ToArray() : [new(0, 1)];
        }
        var faces = new List<Triangle>[Math.Max(mesh.PieceCount, 1)];
        var loose = new bool[faces.Length];
        var tailFaces = new int[faces.Length];
        for(var p = 0; p < faces.Length; p++) faces[p] = new();
        for(var t = 0; t < mesh.Tri.Length; t += 3) {
            int a = mesh.Tri[t], b = mesh.Tri[t + 1], c = mesh.Tri[t + 2];
            if(!known[a] || !known[b] || !known[c]) continue;
            var piece = mesh.Piece[a];
            if(faces[piece].Count == 0) loose[piece] = mesh.Area[a] == (byte)TouchArea.Hair || names[weights[a][0].Bone].StartsWith("j_ex_earring", StringComparison.Ordinal);
            faces[piece].Add(new(a, b, c));
            if(onTail[a] && onTail[b] && onTail[c]) tailFaces[piece]++;
        }
        // (a tail's a piece of its own, held by the hips' bone too where it comes out of them: one that's mostly the tail's bones')
        for(var p = 0; p < faces.Length; p++) loose[p] |= tailFaces[p] * 2 > faces[p].Count;
        // (an arm may go through hair, what dangles from an ear and a tail, which hangs loose over the butt; the rest, skin and what's worn, is one body)
        var body = new BodyData(bones, mesh.Rest, weights, Array.ConvertAll(loose, h => new Piece("skin", h ? PieceMode.Ignore : PieceMode.Barrier)),
            Array.ConvertAll(faces, f => f.ToArray()), BodyData.ArmRegions(bones, shaft: true)).Joined();   // (the shaft its own: a hand round it leaves it out - HandGrasp.cs)
        int head = names.IndexOf("j_kao"), hips = names.IndexOf("j_kosi");
        var hung = new int[bones.Length];
        for(var b = 0; b < hung.Length; b++) hung[b] = b < main ? -1 : names[b].Contains("sippo", StringComparison.Ordinal) ? hips : head;
        return new() {
            Hung = hung, Mesh = mesh, Rig = rig, Main = main, Others = others, Data = body, Spine = new(body),
            Rigs = [new(body, true), new(body, false)], Rest = rest, Model = (Matrix4x4[])rest.Clone(),
            Own = new Placed[main], Change = new Quaternion[main], Put = new Placed[main], Now = new Placed[main], Drawn = new Placed[main],
        };
    }

    /// <summary>They and you are prepared for a hand of yours on them, both as you're dressed now.</summary>
    internal bool ArmReadyFor(nint me, nint them) => armScenes.TryGetValue(them, out var scene) && scene.Theirs is { } theirs && ArmBodyFresh(them, theirs) && ArmBodyFresh(me, scene.Mine);
}
