using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

/// <summary>Whether the dev key's in, and what goes by it.</summary>
internal sealed class DevKey(Settings config) {
    // the dev's character - kept only as a hash of its name and world (no names in the code)
    private const string DevHash = "6276613745d049785df27a13440144f54e7c2016f48c49259e1de28d51478cbe";
    private bool? isDev;
    private string isDevFor = string.Empty;

    /// <summary>(Test) unsynced players count as pairs - only ever for the dev, whatever the setting says.</summary>
    internal bool StrangersTest => config.LeadStrangersTest && IsDev();

    /// <summary>The dev: whoever put the dev key in (/slappy devkey ...) - only its hash is here, nothing about who.</summary>
    internal bool IsDev() {
        var key = config.DevKey ?? string.Empty;
        if(isDev is { } known && isDevFor == key) return known;
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("Slappy&Grabby|key:" + key))).ToLowerInvariant();
        isDevFor = key;
        isDev = key.Length > 0 && hash == DevHash;
        return isDev.Value;
    }
}
