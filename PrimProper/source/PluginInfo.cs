namespace GrabbySlappy;

/// <summary>Build version string and community, support, and repository links for the plugin.</summary>
internal static class PluginInfo {
    /// <summary>This build's version (x.x.xxx).</summary>
    internal static readonly string BuildVersion = typeof(Plugin).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "?";

    internal const string PluginName = "Prim & Proper";
    /// <summary>What this one is made from: Slappy & Grabby, by CandyApple, whose server it syncs through.</summary>
    internal const string OriginalName = "Slappy & Grabby";
    internal const string OriginalSupport = "https://ko-fi.com/candyappleffxiv";
    internal const string Repository = "https://github.com/CandyAppleUwU/SlappyGrabby";
}
