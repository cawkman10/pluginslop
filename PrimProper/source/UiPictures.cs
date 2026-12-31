using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;

namespace GrabbySlappy;

/// <summary>The props' pictures, each in a few sizes in the dll, and the round ground they lie on over the game.</summary>
internal static class UiPictures {
    private static readonly int[] Sizes = [32, 48, 64, 96, 128, 192];

    /// <summary>A picture in the size nearest above how big it's drawn.</summary>
    internal static ISharedImmediateTexture PictureOf(string name, float drawn) {
        var pick = Sizes[^1];
        for(var i = Sizes.Length - 1; i >= 0; i--) if(Sizes[i] >= drawn) pick = Sizes[i];
        return Textures.GetFromManifestResource(typeof(UiPictures).Assembly, $"GrabbySlappy.Ui.{name}_{pick}.png");
    }

    /// <summary>A picture in the middle of a spot. "ground": the round ground itself - "lit": of what's burning, or to be pressed.</summary>
    internal static void Image(ImDrawListPtr draw, string name, Vector2 at, float size, float alpha) {
        if(name is "ground" or "lit") { Look.Disc(draw, at, size * .96f, alpha, name == "lit"); return; }
        // (on whole pixels: half a pixel off, it blurs)
        var min = new Vector2(MathF.Round(at.X - size / 2), MathF.Round(at.Y - size / 2));
        draw.AddImage(HeldWindows.Shown(PictureOf(name, size)).Handle, min, min + new Vector2(MathF.Round(size)), Vector2.Zero, Vector2.One, ImGui.GetColorU32(new Vector4(1, 1, 1, alpha)));
    }
}
