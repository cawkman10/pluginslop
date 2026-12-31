using System;
using System.Collections;
using Newtonsoft.Json.Serialization;

namespace GrabbySlappy;

/// <summary>How our settings are read and written: just as Newtonsoft does it by itself, only it doesn't ask .NET whether one of our classes can be
/// made of a text (none can). .NET kept every class it was ever asked about, and with it the whole plugin: 4.5 MB more each time it was
/// loaded again, till the game was closed.</summary>
internal sealed class SettingsShape : DefaultContractResolver {
    internal static readonly SettingsShape Ours = new();

    protected override JsonContract CreateContract(Type type) =>
        type.Assembly == typeof(SettingsShape).Assembly && !type.IsEnum && !typeof(IEnumerable).IsAssignableFrom(type) ? CreateObjectContract(type) : base.CreateContract(type);
}
