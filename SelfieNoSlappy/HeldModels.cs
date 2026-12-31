using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;

namespace PhoneSelfie;

// The phone and its stick, seen in the world as the game's own loose weapons: a model with no character to it, its bones ours to move.
// Its files come through Penumbra, for every collection, on weapons nothing in the game uses. Without Penumbra they aren't drawn.
/// <summary>The phone and the stick in your hand: asked for, and what they're posed by.</summary>
internal sealed class HeldModels(OwnObjects ownObjects, LooseModels looseModels, HeldLooks looks) {
    /// <summary>That look wanted for them.</summary>
    internal void Want(nint owner, nint slot, string look) => looseModels.LooseWant(owner, slot, look);

    /// <summary>What that's posed by, once it's there. 0: nothing yet.</summary>
    internal nint Of(nint owner, nint slot) => looseModels.LooseOf(owner, slot) is { } one && LooseModels.LooseIsIt(one) ? one.Body : 0;

    /// <summary>What's drawn for them is what it should be: only then is it shown.</summary>
    internal bool Checked(nint owner, nint slot) => looseModels.LooseOf(owner, slot) != null;   // (looked at as it came: HeldLooks.Wrong)

    /// <summary>(Unloading) gone, on the game's own thread. The phone's light with them.</summary>
    internal void End(bool phoneLit, Action unlight) {
        if(!looseModels.LooseAny && ownObjects.Retired == 0 && !phoneLit && !looks.Has) return;
        void Gone() {
            looseModels.LooseNone();
            unlight();
            ownObjects.StepRetired(true);
            looks.AllBack(looseModels.LooseLent.ToArray());
        }
        var job = new LastJob(Gone);
        var done = Framework.RunOnFrameworkThread(job.Run);
        // (not begun by then: called off, or it'd run in the middle of the rest of unloading, or after it. Begun: it's let finish)
        if(!done.Wait(2000) && (job.CallOff() || !done.Wait(5000))) Log.Warning("[models] the phone and its light couldn't be taken away");
    }
}

/// <summary>What a look's files are for a loose weapon: written, given to Penumbra for everybody, taken back.</summary>
internal sealed class HeldLooks(Settings config) {
    private const string Tag = "PhoneSelfieModel", PicturesTag = "PhoneSelfiePictures";
    // (the pictures have the names of a minion's: given to every collection it'd be drawn with them - so ours go by another, as long)
    private const string Named = "/v01_m8146b0001_", Ours = "/psl_m8146b0001_";
    private const string PictureFolder = "chara/monster/m8146/obj/body/b0001/texture";
    private static readonly string[] Pictures = { "n.tex", "m.tex", "id.tex" };

    private bool works, picturesIn, again;
    private double triedAt = -99, addedAt;
    private readonly Dictionary<string, double> givenAt = new();   // (by type: going through colours, not a file for every one of them)
    private Dictionary<string, string>? pictures;

    /// <summary>Penumbra has some of our files.</summary>
    internal bool Has => picturesIn;
    /// <summary>Penumbra takes our files: the phone can be drawn.</summary>
    internal bool Works => works;
    internal void PenumbraStarted() => again = true;

    internal bool May(double now) => works || now - triedAt > 10 || triedAt < 0;
    internal void Doubt(double tried) => (works, triedAt) = (false, tried);
    internal uint Zone() => !config.Enabled || !WorldSteady() || Objects.LocalPlayer == null ? 0 : Client.TerritoryType;

    /// <summary>(The game's tick) true: Penumbra's started again, it has none of our files any more.</summary>
    internal bool Gone(double _) {
        if(!again) return false;
        again = picturesIn = false;
        Doubt(-99);
        return true;
    }

    // ---- the files

    private static string Folder => Path.Combine(Interface.GetPluginConfigDirectory(), "model");

    /// <summary>One of the files that come with the plugin, written out (once, or again if it isn't as it should be).</summary>
    private static string Resource(string name) {
        var file = Path.Combine(Folder, name);
        using var stream = typeof(HeldLooks).Assembly.GetManifestResourceStream("PhoneSelfie.Model." + name) ?? throw new InvalidOperationException($"no such file in the plugin: {name}");
        if(File.Exists(file) && new FileInfo(file).Length == stream.Length) return file;
        Directory.CreateDirectory(Folder);
        using var to = File.Create(file);
        stream.CopyTo(to);
        return file;
    }

    internal static byte[] Renamed(byte[] material) {
        byte[] from = System.Text.Encoding.ASCII.GetBytes(Named), to = System.Text.Encoding.ASCII.GetBytes(Ours);
        var made = (byte[])material.Clone();
        for(var at = made.AsSpan().IndexOf(from); at >= 0; ) {
            to.CopyTo(made, at);
            var next = made.AsSpan(at + to.Length).IndexOf(from);
            at = next < 0 ? -1 : at + to.Length + next;
        }
        return made;
    }

    /// <summary>A look's material: silver, with the case (the stick's grip) the colour that's picked.</summary>
    internal static byte[] Material(string look) {
        var skin = new ModelLook();
        // (picked as you see it, the table's is linear)
        if(HandlePart(look) is { } colour) skin.Case = new Vector3(MathF.Pow(colour.X, 2.2f), MathF.Pow(colour.Y, 2.2f), MathF.Pow(colour.Z, 2.2f));
        var phone = TypePart(look) == PhoneType;
        if(phone) skin.CaseRough = 0.38f;   // (a phone case: a little shiny)
        else {
            // (the stick: brushed metal, not a mirror - polished, the rod was all stretched streaks; a matt grip)
            skin.MetalRough = MathF.Max(skin.MetalRough, 0.45f);
            skin.Shine = MathF.Min(skin.Shine, 0.7f);
            skin.CaseRough = 0.6f;
        }
        return Renamed(BuildMaterial(skin, phone));
    }

    private bool oldGone;
    private string MaterialFile(string look) {
        Directory.CreateDirectory(Folder);
        if(!oldGone) {
            oldGone = true;
            foreach(var old in Directory.GetFiles(Folder, "look_*.mtrl")) try { File.Delete(old); } catch(Exception) { }
        }
        var bytes = Material(look);
        var file = Path.Combine(Folder, $"look_{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))[..16].ToLowerInvariant()}.mtrl");
        if(!File.Exists(file)) File.WriteAllBytes(file, bytes);
        return file;
    }

    private static string ModelPath(ushort weapon) => $"chara/weapon/w{weapon:0000}/obj/body/b0001/model/w{weapon:0000}b0001.mdl";

    // ---- given to Penumbra

    private static int Give(string tag, Dictionary<string, string> files) => PenumbraFunc<string, Dictionary<string, string>, string, int, int>("Penumbra.AddTemporaryModAll.V5", tag, files, string.Empty, 99);
    private static bool Gives(string game, string file) =>
        string.Equals(PenumbraFunc<string, string>("Penumbra.ResolveDefaultPath", game).Replace('/', '\\'), file.Replace('/', '\\'), StringComparison.OrdinalIgnoreCase);

    private bool GivePictures() {
        pictures ??= Pictures.ToDictionary(p => PictureFolder + Ours + p, p => Resource("v01_m8146b0001_" + p));
        if(!picturesIn) picturesIn = Give(PicturesTag, new(pictures)) == 0;
        return picturesIn;
    }

    /// <summary>Whether Penumbra gives a model that's nobody's our files: looked at again now and then.</summary>
    internal bool Ready(double now) {
        if(works) return true;
        if(now - triedAt < 10 && triedAt >= 0) return false;
        try {
            if(!picturesIn) addedAt = now;
            var there = GivePictures();
            var (game, file) = pictures!.First();
            works = there && Gives(game, file);
            if(!works && there && now - addedAt < 1) return false;   // (not in place yet)
            triedAt = now;
        } catch(Exception ex) { triedAt = now; Log.Warning($"[models] Penumbra: {ex.Message}"); }
        if(!works) Log.Warning("[models] Penumbra isn't there, or doesn't take our files: the phone isn't drawn in your hand");
        return works;
    }

    /// <summary>A look's files given to the weapon lent to it. False: not yet - or, with a why, not at all.</summary>
    internal bool Given(LooseModels.LooseSlot slot, string look, nint owner, double now, out string? why) {
        why = null;
        if(slot.Look != look) {
            var type = TypePart(look);
            if(givenAt.TryGetValue(type, out var last) && now - last < .4) return false;
            if(!GivePictures()) { why = "Penumbra didn't take its pictures"; return false; }
            string model = Resource($"m8146b0001_{type}.mdl"), material = MaterialFile(look), root = $"chara/weapon/w{slot.Weapon:0000}/";
            (slot.File, slot.Material) = (FileNameOf(model), FileNameOf(material));
            slot.Look = string.Empty;
            var added = Give($"{Tag}{slot.Weapon}", new() {
                [ModelPath(slot.Weapon)] = model,
                [$"{root}skeleton/base/b0001/skl_w{slot.Weapon:0000}b0001.sklb"] = Resource("skl_m8146b0001.sklb"),
                [$"{root}obj/body/b0001/material/v0001/{FileNameOf(ModelMaterialPath)}"] = material,
            });
            if(added != 0) { why = $"Penumbra didn't take its files ({added})"; return false; }
            slot.Lent = true;
            (slot.Look, slot.Model, slot.UsedAt, slot.FiledAt) = (look, model, now, now);
            givenAt[type] = now;
        }
        // (in place at once - or a moment later, if Penumbra's at something)
        if(slot.Model.Length > 0) {
            if(Gives(ModelPath(slot.Weapon), slot.Model)) slot.Model = string.Empty;
            else { if(now - slot.FiledAt > 2) { slot.Look = string.Empty; why = "Penumbra doesn't give its files"; } return false; }
        }
        return true;
    }

    /// <summary>A weapon's files taken back: it's its own again.</summary>
    internal static void Back(ushort weapon) => PenumbraFunc<string, int, int>("Penumbra.RemoveTemporaryModAll.V5", $"{Tag}{weapon}", 99);

    /// <summary>(Unloading) all of it taken back.</summary>
    internal void AllBack(IEnumerable<ushort> lent) {
        if(!picturesIn) return;
        picturesIn = false;
        foreach(var tag in lent.Select(weapon => $"{Tag}{weapon}").Append(PicturesTag))
            try { PenumbraFunc<string, int, int>("Penumbra.RemoveTemporaryModAll.V5", tag, 99); } catch(Exception) { }
    }

    /// <summary>What's wrong with one that's done loading. Null: it came as what it was made for.</summary>
    internal static unsafe string? Wrong(LooseModels.LooseModel next, byte state) {
        if(state != OwnObjects.LooseLoaded) return $"not loaded ({state})";
        var file = ModelFile(next.Model);
        if(file == null || !FileNameOf(file).Equals(next.File, StringComparison.OrdinalIgnoreCase)) return $"came as {(file == null ? "nothing" : FileNameOf(file))}";
        if(MaterialFile(next.Model) is { } material && !FileNameOf(material).Equals(next.Material, StringComparison.OrdinalIgnoreCase)) return $"came in {FileNameOf(material)}";
        var pose = ModelPose(next.Model, out _);
        return pose == null || ModelBone(pose, "j_leash_00") < 0 ? "none of our bones" : null;
    }

    private static unsafe string? ModelFile(nint model) {
        var characterBase = (CharacterBase*)model;
        if(characterBase->SlotCount <= 0 || characterBase->Models == null) return null;
        var first = characterBase->Models[0];
        if(first == null || first->ModelResourceHandle == null) return null;
        var name = ResourcePath(ref first->ModelResourceHandle->ResourceHandle.FileName);
        return string.IsNullOrEmpty(name) ? null : name;
    }

    private static unsafe string? MaterialFile(nint model) {
        var characterBase = (CharacterBase*)model;
        if(characterBase->SlotCount <= 0 || characterBase->Models == null) return null;
        var first = characterBase->Models[0];
        if(first == null || first->MaterialCount <= 0 || first->Materials == null) return null;
        var material = first->Materials[0];
        if(material == null || material->MaterialResourceHandle == null) return null;
        var name = ResourcePath(ref ((FFXIVClientStructs.FFXIV.Client.System.Resource.Handle.ResourceHandle*)material->MaterialResourceHandle)->FileName);
        return string.IsNullOrEmpty(name) ? null : name;
    }
}
