using System;
using System.Collections.Generic;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.FFXIV.Common.Math;
using ObjectKind = FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectKind;
using SceneLight = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Light;
using SceneObjectType = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType;
using SceneObject = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object;
using CharacterStruct = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace PhoneSelfie;

/// <summary>The one who makes what's ours in the world - characters, loose models, the phone's light - and takes it away again: nobody else calls the game
/// for it. When and whether is decided by the rules in OwnObjects.cs.</summary>
/// <param name="hooked">Whether there's a bone update to take them away in.</param>
/// <param name="now">Seconds.</param>
internal sealed class OwnObjects(Func<double> now) {
    private readonly OwnCharacters characters = new();   // every copy made (so none is ever left behind)
    internal int Count => characters.Count;
    internal const int MadeSlots = 240;   // (the ones the game makes characters in)

    // (objects of ours taken away: not at once from the UI - queued, and taken away in the bone update once every plugin's
    // done with this frame - see OnRender)
    private volatile bool objectsGoing;                          // (said and asked on the game's thread, as far as read)

    /// <summary>(Unloading) nothing's made any more, and what's let go of from now on goes at once: no bone update comes for it.</summary>
    internal void AllGo() => objectsGoing = true;
    internal bool AllGoing => objectsGoing;

    // ---- how many there's room for. The game goes through every skeleton there is each frame - everyone's body, clothes, weapons, mounts, and
    // each loose model of ours - and has a list for them with 2048 places. One more, and it crashes (seen at 2051, 25 December 2026). So they're
    // counted, and none of ours is made once there's hardly any room left: what the zone itself brings comes first.

    internal const int SkeletonPlaces = 2048;
    internal const int SkeletonsFull = 1900;   // (no more of ours from here on; from here on some of the test props go)
    private int skeletonsNow, skeletonsOurs, looseComing, charactersComing;
    private long skeletonsAt;
    private bool saidFull;
    /// <summary>Room for one, with that many places to spare.</summary>
    internal bool RoomForSkeleton(int spare = 0) => SkeletonRoom(skeletonsNow, looseComing + charactersComing + spare);

    /// <summary>(The game's tick) how many there are. Not to be told just now - logged out, nobody there: as many others as there were.</summary>
    internal unsafe void CountSkeletons(LooseModels models) {
        var now = Environment.TickCount64;
        if(now - skeletonsAt < (skeletonsNow > 1200 ? 0 : 500)) return;
        skeletonsAt = now;
        var listed = SkeletonsListed();
        // (keep a place for each new character until a fresh count includes its skeleton)
        if(listed != null && charactersComing > 0) charactersComing = characters.WaitingForDraw(static who => SkeletonOf(who) != null);
        // (loose models are known in any case, each has one: never fewer than those and a few people)
        var (ours, loading) = models.LooseSkeletons();
        looseComing = loading;
        (skeletonsNow, skeletonsOurs) = (Math.Max(ours + 60, listed ?? skeletonsNow - skeletonsOurs + ours), ours);
        if(RoomForSkeleton()) saidFull = false;
    }

    private static unsafe Skeleton* SkeletonOf(nint address) {
        var who = ObjectAt(address);
        if(who == null) return null;
        var draw = who->DrawObject;
        return draw != null && draw->Object.GetObjectType() == SceneObjectType.CharacterBase ? ((CharacterBase*)draw)->Skeleton : null;
    }

    /// <summary>Gone along the list they're in, from your own. Stopped a little past what fits. Null: yours isn't there.</summary>
    internal static unsafe int? SkeletonsListed() {
        if(Objects.LocalPlayer is not { } me) return null;
        var mine = SkeletonOf(me.Address);
        if(mine == null) return null;
        // (what's in it is told by its kind: anything else is the list's end)
        var kind = (nint)mine->VirtualTable; var n = 1; const int most = SkeletonPlaces + 64;
        var s = mine->LinkedListNext;
        for(; s != null && s != mine && (nint)s->VirtualTable == kind && n < most; s = s->LinkedListNext) n++;
        if(s == mine) return n;                                  // (once round: all of them)
        for(s = mine->LinkedListPrevious; s != null && s != mine && (nint)s->VirtualTable == kind && n < most; s = s->LinkedListPrevious) n++;
        return n;
    }

    /// <summary>Whether there's room for that many more, those still loading counted in.</summary>
    internal static bool SkeletonRoom(int there, int coming) => there + coming < SkeletonsFull;

    internal const byte LooseLoaded = 3, LooseFailed = 4;         // (as the game asks it: IsPrimaryLoaded)

    private readonly RetiredModels retired = new(InTheWorld, m => LooseState(m) is LooseLoaded or LooseFailed, LooseHidden, LooseDestroyed);   // (let go of, not destroyed yet)
    internal int Retired => retired.Count;

    /// <summary>A loose model let go of: hidden in the next of the game's ticks (StepRetired), destroyed in one a moment later.</summary>
    /// <param name="ended">(Still loading) told once that's over.</param>
    internal void LetGo(nint model, double madeAt, Action? ended) => retired.Add(model, madeAt, now(), ended);

    /// <summary>...a light: the same way. There's nothing of it to load.</summary>
    internal void LetGoOfLight(nint light) => retired.Add(light, double.NegativeInfinity, now(), null);

    /// <summary>(The game's tick, on its own thread.) All: every one now, whatever it's doing.</summary>
    internal void StepRetired(bool all) {
        if(retired.Step(now(), all) is > 0 and var gone) Log.Warning($"[own] {gone} loose models or lights weren't in the world any more: not destroyed");
    }

    /// <summary>A light in the world, at no place yet. 0: the game made none.</summary>
    internal unsafe nint MakeLight(LightShape shape) {
        var made = (nint)SceneLight.Create(shape, default(ReadOnlySpan<byte>), null);
        retired.Made(made);
        return made;
    }

    /// <summary>Whether that light's still there - the world's asked, the light itself only if it's in it: the game clears them too.
    /// (Another one made in its place isn't told apart.)</summary>
    internal static unsafe bool LightThere(nint light) {
        var world = World.Instance();
        if(world == null || light == 0) return false;
        var seen = 0;
        foreach(var child in world->Object.ChildObjects) {
            if(child == null || ++seen > MostInTheWorld) return false;
            if((nint)child == light) return child->GetObjectType() == SceneObjectType.Light;
        }
        return false;
    }

    /// <summary>A loose weapon in the world, not seen yet. Null: wait for room. 0: the game made none.</summary>
    internal unsafe nint? MakeWeapon(ushort weapon) {
        if(!RoomForSkeleton()) return null;
        var info = new WeaponCreateInfo { WeaponModelId = new FFXIVClientStructs.FFXIV.Client.Game.Character.WeaponModelId { Id = weapon, Type = 1, Variant = 1 } };
        var made = Weapon.Create(&info);
        if(made == null) return 0;
        looseComing++;
        retired.Made((nint)made);
        var draw = (DrawObject*)made;
        draw->IsVisible = false;                                 // (till it's known to be ours, and where it goes)
        draw->Object.Rotation = Quaternion.Identity;
        return (nint)made;
    }

    internal static unsafe byte LooseState(nint model) => ((DrawObject*)model)->LoadState;
    internal static unsafe void LooseHidden(nint model) => ((DrawObject*)model)->IsVisible = false;

    // (as the game lets go of its own: what it's drawn with, then itself)
    internal static unsafe void LooseDestroyed(nint model) {
        var weapon = (SceneObject*)model;
        weapon->CleanupRender();
        weapon->Dtor(1);
    }

    private const int MostInTheWorld = 100000;   // (more than there ever are: its ring's broken)

    /// <summary>All that's in the world now (once round: its last one's next is its first). False: there's no world.</summary>
    internal static unsafe bool InTheWorld(HashSet<nint> there) {
        var world = World.Instance();
        if(world == null) return false;
        foreach(var child in world->Object.ChildObjects) if(child == null || !there.Add((nint)child) || there.Count > MostInTheWorld) break;
        return true;
    }
}
