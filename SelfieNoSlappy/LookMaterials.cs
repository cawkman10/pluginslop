using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

namespace PhoneSelfie;

/// <summary>What a look's colour table is made from: the metal (camera ring, rod), the case or grip.</summary>
internal sealed class ModelLook {
    // (silver)
    public Vector3 Metal = new(0.98f, 0.98f, 1.00f), Case = new(0.020f, 0.020f, 0.022f);
    public float MetalRough = 0.12f, Shine = 2.0f, CaseRough = 0.55f;
}

/// <summary>The phone's and the stick's material (.mtrl), byte by byte. No game in here.</summary>
internal static class LookMaterials {
    // ---- the .mtrl: as the gold rings' (shader keys, constants, sampler flags), the model's own textures, the colour
    // table's pair 0 (rows 0-1) the case, pair 1 (rows 2-3) the metal
    private static readonly (uint Key, uint Value)[] SkinKeys = { (0xF52CCF05, 0xA7D2FF60), (0xD2777173, 0xF35F5131), (0x40D1481E, 0x337C6BC4) };
    private static readonly (uint Id, float Value)[] SkinConstants = {
        (0x29AC0223, 0.5f), (0xD925FF32, 0.5f), (0xB7FA33E2, 1f), (0xB5545FBB, 1f), (0x641E0F22, 1f), (0xD26FF0AE, 1f),
        (0xD62BF368, 2f), (0xD07A6A65, 0f), (0xAD94E254, 0f), (0x39551220, 0f), (0xB61D7498, 0f), (0x5351646E, 0f), (0x6421DD30, 0f),
    };
    private static readonly (uint Id, uint Flags, byte Texture)[] SkinSamplers = { (0x0C5EC1F1, 0x000F8355, 0), (0x8A4E82B6, 0x000F8015, 1), (0x565F8FD8, 0x000F8355, 2) };

    internal static float[] SkinRow(Vector3 diffuse, float roughness, float metalness, float shine, Vector3 glow) {
        var r = new float[] { 1, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 1, 0.1f, 0.2f, 5, 0, 0.5f, 0, 0, 0, 0, 0, 0, 0, 0, 0.008f, 1, 0, 16, 0, 0, 16 };
        r[0] = diffuse.X; r[1] = diffuse.Y; r[2] = diffuse.Z;
        r[4] = r[5] = r[6] = shine;
        r[8] = glow.X; r[9] = glow.Y; r[10] = glow.Z;
        r[16] = roughness;
        r[18] = metalness;
        return r;
    }

    internal static byte[] BuildMaterial(ModelLook look, bool phone) {
        const string tex = "chara/monster/m8146/obj/body/b0001/texture/";
        var textures = new[] { tex + "v01_m8146b0001_n.tex", tex + "v01_m8146b0001_m.tex", tex + "v01_m8146b0001_id.tex" };
        // the strings
        var strings = new MemoryStream();
        var textureOffsets = new List<ushort>();
        void Add(string s) { var b = Encoding.ASCII.GetBytes(s); strings.Write(b); strings.WriteByte(0); }
        foreach(var t in textures) { textureOffsets.Add((ushort)strings.Length); Add(t); }
        var uvOffset = (ushort)strings.Length; Add("map1");
        var colorSetOffset = (ushort)strings.Length; Add("colorSet1");
        var shaderOffset = (ushort)strings.Length; Add("character.shpk");
        while(strings.Length % 4 != 0) strings.WriteByte(0);
        // the colour table: 32 rows of 32 halves (+ an unused dye table)
        var cover = SkinRow(look.Case, Math.Clamp(look.CaseRough, 0.02f, 1), 0, 1, Vector3.Zero);
        var metal = SkinRow(look.Metal, Math.Clamp(look.MetalRough, 0.02f, 1), 1, Math.Max(look.Shine, 0), Vector3.Zero);
        // (pair 2, rows 4-5: dark plastic)
        var plastic = SkinRow(new Vector3(0.015f, 0.015f, 0.017f), 0.45f, 0, 1, Vector3.Zero);
        // (pair 3, rows 6-7: the phone's screen - dark glass, glowing softly; the stick has none of it)
        var screen = phone ? SkinRow(new Vector3(0.015f, 0.02f, 0.03f), 0.06f, 0, 1.4f, new Vector3(0.10f, 0.14f, 0.22f))
                           : SkinRow(new Vector3(0.30f, 0.16f, 0.065f), 0.85f, 0, 0.6f, Vector3.Zero);
        var table = new MemoryStream();
        var w = new BinaryWriter(table);
        for(var row = 0; row < 32; row++) foreach(var f in row switch { 2 or 3 => metal, 4 or 5 => plastic, 6 or 7 => screen, _ => cover }) w.Write((Half)f);
        w.Write(new byte[128]);
        var dataSet = table.ToArray();
        // the body after the header
        var body = new MemoryStream();
        var b = new BinaryWriter(body);
        foreach(var o in textureOffsets) { b.Write(o); b.Write((ushort)0); }
        b.Write(uvOffset); b.Write((ushort)0);
        b.Write(colorSetOffset); b.Write((ushort)0);
        b.Write(strings.ToArray());
        var additional = new byte[] { 0x3C, 0x05, 0x00, 0x00 };
        b.Write(additional);
        b.Write(dataSet);
        b.Write((ushort)(SkinConstants.Length * 4)); b.Write((ushort)SkinKeys.Length); b.Write((ushort)SkinConstants.Length);
        b.Write((ushort)SkinSamplers.Length); b.Write((ushort)13); b.Write((ushort)0);
        foreach(var (key, value) in SkinKeys) { b.Write(key); b.Write(value); }
        for(var i = 0; i < SkinConstants.Length; i++) { b.Write(SkinConstants[i].Id); b.Write((ushort)(i * 4)); b.Write((ushort)4); }
        foreach(var (id, flags, texture) in SkinSamplers) { b.Write(id); b.Write(flags); b.Write(texture); b.Write((byte)0); b.Write((byte)0); b.Write((byte)0); }
        foreach(var (_, value) in SkinConstants) b.Write(value);
        var bodyBytes = body.ToArray();
        var file = new MemoryStream();
        var h = new BinaryWriter(file);
        h.Write(0x01030000u);
        h.Write((ushort)(16 + bodyBytes.Length));
        h.Write((ushort)dataSet.Length);
        h.Write((ushort)strings.Length);
        h.Write(shaderOffset);
        h.Write((byte)textures.Length); h.Write((byte)1); h.Write((byte)1); h.Write((byte)additional.Length);
        h.Write(bodyBytes);
        return file.ToArray();
    }
}
