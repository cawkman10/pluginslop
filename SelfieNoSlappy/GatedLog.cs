using System;
using Dalamud.Plugin.Services;

namespace PhoneSelfie;

/// <summary>Dalamud's log, quiet unless logging is on (the settings window) - errors always get through.</summary>
public sealed class GatedLog(Func<IPluginLog> raw) {
    internal void Error(string text) => raw().Error(text);
    internal void Error(Exception ex, string text) => raw().Error(ex, text);
    internal void Warning(string text) { if(Logging.LoggingOn) raw().Warning(text); }
    internal void Warning(Exception ex, string text) => raw().Warning(ex, text);
    internal void Information(string text) { if(Logging.LoggingOn) raw().Information(text); }
    internal void Trace(string area, string text) { if(Logging.LoggingOn) raw().Information($"[{area}] {text}"); }
    internal void Debug(string text) { if(Logging.LoggingOn) raw().Debug(text); }
}
