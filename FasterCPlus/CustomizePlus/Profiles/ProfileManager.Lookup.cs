using CustomizePlus.GameData.Extensions;
using CustomizePlus.Profiles.Data;
using Penumbra.GameData.Actors;
using Penumbra.GameData.Enums;
using Penumbra.String;

namespace CustomizePlus.Profiles;

public partial class ProfileManager
{
    /// <summary>
    /// Enabled profiles by the name of the players and retainers they are assigned to, highest priority first.
    /// With a lot of synced people around there is one temporary profile for each of them, so looking through all profiles for everyone adds up.
    /// </summary>
    private readonly Dictionary<ByteString, List<Profile>> _profilesByName = new(NameComparer.Instance);

    /// <summary> Enabled profiles which are assigned to anything else, highest priority first. </summary>
    private readonly List<Profile> _profilesWithoutName = new();

    private static readonly List<Profile> NoProfiles = new();

    private volatile int _revision;
    private int _lookupRevision = -1;
    private long _lookupExpiration;
    private readonly System.Threading.Lock _lookupLock = new();

    /// <summary>
    /// Changes whenever a different profile might apply to somebody
    /// </summary>
    public int Revision
        => _revision;

    private void InvalidateLookup()
        => System.Threading.Interlocked.Increment(ref _revision);

    /// <summary>
    /// Returns the profile that should be applied to the given object right now.
    /// Same as the first result of <see cref="GetEnabledProfilesByActor"/>.
    /// </summary>
    public Profile? GetFirstEnabledProfileByActor(ActorIdentifier actorIdentifier)
    {
        if (_objectManager.IsInLobby && !_configuration.ProfileApplicationSettings.ApplyInLobby)
            return null;

        (actorIdentifier, _) = _gameObjectService.GetTrueActorForSpecialTypeActor(actorIdentifier);

        if (!actorIdentifier.IsValid)
            return null;

        if (_templateEditorManager.IsEditorActive && _templateEditorManager.EditorProfile.Enabled && IsProfileAppliesToActor(_templateEditorManager.EditorProfile, actorIdentifier))
            return _templateEditorManager.EditorProfile;

        lock (_lookupLock)
        {
            UpdateLookup();

            var candidates = actorIdentifier.Type is IdentifierType.Player or IdentifierType.Retainer
                ? _profilesByName.GetValueOrDefault(actorIdentifier.PlayerName, NoProfiles)
                : _profilesWithoutName;

            foreach (var profile in candidates)
            {
                if (profile.Enabled && IsProfileAppliesToActor(profile, actorIdentifier))
                    return profile;
            }
        }

        return GetDefaultProfilesForActor(actorIdentifier).FirstOrDefault();
    }

    private void UpdateLookup()
    {
        //the expiration is only there to be safe, everything that changes profiles is expected to raise an event
        var revision = _revision;
        var now = Environment.TickCount64;
        if (_lookupRevision == revision && now < _lookupExpiration)
            return;

        _lookupRevision = revision;
        _lookupExpiration = now + 1000;

        _profilesByName.Clear();
        _profilesWithoutName.Clear();

        foreach (var profile in Profiles.OrderByDescending(x => x.Priority))
        {
            if (!profile.Enabled)
                continue;

            foreach (var character in profile.Characters)
            {
                List<Profile> list;
                if (character.Type is IdentifierType.Player or IdentifierType.Retainer)
                {
                    if (!_profilesByName.TryGetValue(character.PlayerName, out list!))
                        _profilesByName[character.PlayerName] = list = new List<Profile>();
                }
                else
                {
                    list = _profilesWithoutName;
                }

                if (list.Count == 0 || list[^1] != profile)
                    list.Add(profile);
            }
        }
    }

    private bool IsProfileAppliesToActor(Profile profile, ActorIdentifier actorIdentifier)
    {
        //default profile check is done later
        if (profile == DefaultProfile)
            return false;

        if (profile == DefaultLocalPlayerProfile)
            return false;

        if (actorIdentifier.Type == IdentifierType.Owned)
        {
            if (profile.IsTemporary)
            {
                foreach (var character in profile.Characters)
                {
                    if (character.Matches(actorIdentifier))
                        return true;
                }

                return false;
            }

            if (!actorIdentifier.IsOwnedByLocalPlayer())
                return false;
        }

        foreach (var character in profile.Characters)
        {
            if (character.MatchesIgnoringOwnership(actorIdentifier))
                return true;
        }

        return false;
    }

    private IEnumerable<Profile> GetDefaultProfilesForActor(ActorIdentifier actorIdentifier)
    {
        if (DefaultLocalPlayerProfile != null && DefaultLocalPlayerProfile.Enabled)
        {
            var currentPlayer = _actorManager.GetCurrentPlayer();
            if (_objectManager.IsInLobby || (currentPlayer.IsValid && currentPlayer.Matches(actorIdentifier)))
                yield return DefaultLocalPlayerProfile;
        }

        if (DefaultProfile != null &&
            DefaultProfile.Enabled &&
            (actorIdentifier.Type == IdentifierType.Player || actorIdentifier.Type == IdentifierType.Retainer))
            yield return DefaultProfile;
    }

    /// <summary> Names are compared without regard to case, like the identifiers they belong to do it. </summary>
    private sealed class NameComparer : IEqualityComparer<ByteString>
    {
        public static readonly NameComparer Instance = new();

        public bool Equals(ByteString? x, ByteString? y)
            => x is null ? y is null : x.EqualsCi(y);

        public int GetHashCode(ByteString name)
        {
            var hash = 2166136261u;
            foreach (var b in name.Span)
                hash = (hash ^ (b is >= (byte)'A' and <= (byte)'Z' ? (uint)(b + 32) : b)) * 16777619u;
            return (int)hash;
        }
    }
}
