using Luna;
using Penumbra.GameData.Actors;

namespace Penumbra.GameData.Interop;

/// <summary>
/// A single actor with its label and the list of associated game objects.
/// </summary>
public readonly struct ActorData
{
    public readonly List<Actor> Objects;
    /// <summary> Only created when somebody asks for it, since that is a rather expensive thing to do for each object. </summary>
    public string Label
        => _label ?? _identifier.ToString();

    private readonly string?         _label;
    private readonly ActorIdentifier _identifier;

    public bool Valid
        => Objects.Count > 0;

    public ActorData(Actor actor, string label)
    {
        Objects = [actor];
        _label  = label;
    }

    public ActorData(Actor actor, ActorIdentifier identifier)
    {
        Objects     = [actor];
        _identifier = identifier;
    }

    public static readonly ActorData Invalid = new(false);

    private ActorData(bool _)
    {
        Objects = [];
        _label  = string.Empty;
    }

    public LazyString ToLazyString(string invalid)
    {
        var objects = Objects;
        return Valid
            ? new LazyString(() => string.Join(", ", objects.Select(o => o.ToString())))
            : new LazyString(invalid);
    }

    private ActorData(List<Actor> objects, string label)
    {
        Objects = objects;
        _label  = label;
    }

    public ActorData OnlyGPose()
        => new(Objects.Where(o => o.IsGPoseOrCutscene).ToList(), Label);
}
