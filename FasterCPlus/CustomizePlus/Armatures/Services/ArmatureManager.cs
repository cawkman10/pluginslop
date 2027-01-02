using CustomizePlus.Armatures.Data;
using CustomizePlus.Armatures.Events;
using CustomizePlus.Armatures.Runtime;
using CustomizePlus.Core.Data;
using CustomizePlus.Core.Extensions;
using CustomizePlus.Game.Services;
using CustomizePlus.Game.Services.GPose;
using CustomizePlus.GameData.Extensions;
using CustomizePlus.Profiles;
using CustomizePlus.Profiles.Data;
using CustomizePlus.Profiles.Events;
using CustomizePlus.Templates.Events;
using Dalamud.Plugin.Services;
using Penumbra.GameData.Actors;
using Penumbra.GameData.Enums;
using Penumbra.GameData.Interop;

namespace CustomizePlus.Armatures.Services;

public unsafe sealed class ArmatureManager : IDisposable
{
    private readonly ProfileManager _profileManager;
    private readonly IObjectTable _objectTable;
    private readonly GameObjectService _gameObjectService;
    private readonly TemplateChanged _templateChangedEvent;
    private readonly ProfileChanged _profileChangedEvent;
    private readonly Logger _logger;
    private readonly FrameworkManager _framework;
    private readonly ActorObjectManager _objectManager;
    private readonly ActorManager _actorManager;
    private readonly GPoseService _gposeService;
    private readonly ArmatureChanged _event;
    private readonly EmoteService _emoteService;

    /// <summary>
    /// This is a movement flag for every object. Used to prevent calls to ApplyRootTranslation from both movement and render hooks.
    /// I know there are less than 1000 objects in object table but I want to be semi-protected from object table getting bigger in the future.
    /// </summary>
    private readonly bool[] _objectMovementFlagsArr = new bool[1000];

    public Dictionary<ActorIdentifier, Armature> Armatures { get; private set; } = new();

    /// <summary>
    /// How often everything is looked at again even though nothing is known to have changed.
    /// </summary>
    private const int FullRefreshIntervalMs = 250;

    /// <summary> Armatures whose actor exists, together with all objects that count as a sign of life. </summary>
    private readonly List<(Armature Armature, List<Actor> Objects)> _present = new();

    /// <summary> Armatures whose actor does not exist right now. </summary>
    private readonly List<(Armature Armature, bool CanExpire)> _absent = new();

    /// <summary> Actors which would get an armature if they were rendered. </summary>
    private readonly List<List<Actor>> _waiting = new();

    /// <summary> Special actors (inspect window etc.) without armature. Who they stand for can change at any time. </summary>
    private readonly List<(ActorIdentifier Identifier, List<Actor> Objects)> _undecided = new();

    /// <summary> What the movement hook has to move, by object index. </summary>
    private readonly MovementTarget[] _movementTargets = new MovementTarget[1000];
    private readonly List<int> _movementTargetIndices = new();

    private struct MovementTarget
    {
        public nint Address;
        public uint EntityId;
        public Armature? Armature;
    }

    private int _lastObjectGeneration = -1;
    private int _lastProfileRevision = -1;
    private long _nextFullRefresh;
    private bool _forceFullRefresh = true;
    private readonly Func<ActorBinding, bool> _hasScalableRoot;

    /// <summary>
    /// Whether anyone visible has a changed root position. The movement hook has nothing to do otherwise.
    /// </summary>
    public bool IsMovementHookNeeded { get; private set; }

    public ArmatureManager(
        ProfileManager profileManager,
        IObjectTable objectTable,
        GameObjectService gameObjectService,
        TemplateChanged templateChangedEvent,
        ProfileChanged profileChangedEvent,
        Logger logger,
        FrameworkManager framework,
        ActorObjectManager objectManager,
        ActorManager actorManager,
        GPoseService gposeService,
        ArmatureChanged @event,
        EmoteService emoteService)
    {
        _profileManager = profileManager;
        _objectTable = objectTable;
        _gameObjectService = gameObjectService;
        _templateChangedEvent = templateChangedEvent;
        _profileChangedEvent = profileChangedEvent;
        _logger = logger;
        _framework = framework;
        _objectManager = objectManager;
        _actorManager = actorManager;
        _gposeService = gposeService;
        _event = @event;
        _emoteService = emoteService;
        _hasScalableRoot = binding => _gameObjectService.IsActorHasScalableRoot(binding.Actor);

        _templateChangedEvent.Subscribe(OnTemplateChange, TemplateChanged.Priority.ArmatureManager);
        _profileChangedEvent.Subscribe(OnProfileChange, ProfileChanged.Priority.ArmatureManager);
    }

    public void Dispose()
    {
        _templateChangedEvent.Unsubscribe(OnTemplateChange);
        _profileChangedEvent.Unsubscribe(OnProfileChange);
    }

    /// <summary>
    /// Main rendering function, called from rendering hook
    /// </summary>
    public void OnRender()
    {
        try
        {
            RefreshArmatures();
            ApplyArmatureTransforms();
        }
        catch (Exception ex)
        {
            _logger.Error($"Exception while rendering armatures:\n\t{ex}");
        }
    }

    /// <summary>
    /// Function called when game object movement is detected
    /// </summary>
    public void OnGameObjectMove(Actor actor)
    {
        var index = actor.AsObject->ObjectIndex;
        if (index >= _movementTargets.Length)
            return;

        ref var target = ref _movementTargets[index];
        if (target.Address != actor.Address || target.Armature is not { } armature || target.EntityId != actor.AsObject->EntityId)
            return;

        if (armature.IsBuilt && armature.IsVisible)
        {
            _objectMovementFlagsArr[index] = true;
            ApplyRootTranslation(armature, actor);
        }
    }

    /// <summary>
    /// Force profile rebind for all armatures
    /// </summary>
    public void RebindAllArmatures()
    {
        foreach (var kvPair in Armatures)
            kvPair.Value.IsPendingProfileRebind = true;
    }

    /// <summary>
    /// Deletes armatures which no longer have actor associated with them and creates armatures for new actors
    /// </summary>
    private void RefreshArmatures()
    {
        var currentTime = DateTime.UtcNow;
        var objectGeneration = _objectManager.Generation;
        var profileRevision = _profileManager.Revision;

        if (!_forceFullRefresh
            && objectGeneration == _lastObjectGeneration
            && profileRevision == _lastProfileRevision
            && !Armature.AnyRebindRequested
            && Environment.TickCount64 < _nextFullRefresh
            && TryQuickRefresh(currentTime))
            return;

        //everything that happens from here on might already be the reason for the next full refresh
        _forceFullRefresh = true;
        Armature.AnyRebindRequested = false;

        FullRefresh(currentTime);
        RememberActors(objectGeneration != _lastObjectGeneration);

        _lastObjectGeneration = objectGeneration;
        _lastProfileRevision = profileRevision;
        _nextFullRefresh = Environment.TickCount64 + FullRefreshIntervalMs;
        _forceFullRefresh = false;
    }

    /// <summary>
    /// Does the part of <see cref="FullRefresh"/> that is left when neither objects nor profiles changed.
    /// </summary>
    /// <returns>False if it turns out that a full refresh is required after all</returns>
    private bool TryQuickRefresh(DateTime currentTime)
    {
        foreach (var (armature, canExpire) in _absent)
        {
            if (canExpire && (armature.LastSeen <= currentTime.AddSeconds(-30) || armature.ActorIdentifier.Type == IdentifierType.Special))
                return false;
        }

        foreach (var objects in _waiting)
        {
            if (IsAnyRendered(objects))
                return false;
        }

        foreach (var (identifier, objects) in _undecided)
        {
            if (IsAnyRendered(objects) && _profileManager.GetFirstEnabledProfileByActor(identifier) != null)
                return false;
        }

        foreach (var (armature, _) in _absent)
            armature.IsVisible = armature.LastSeen.AddSeconds(1) >= currentTime;

        foreach (var (armature, objects) in _present)
        {
            armature.IsVisible = armature.LastSeen.AddSeconds(1) >= currentTime;
            if (!IsAnyRendered(objects))
                continue;

            //was not rendered when the rebind was requested
            if (armature.IsPendingProfileRebind)
                return false;

            armature.UpdateLastSeen(currentTime);
            LinkSkeleton(armature, armature.Bindings[0].Actor);
        }

        return true;
    }

    /// <summary>
    /// Sort armatures and actors by what has to be done for them in the following frames.
    /// </summary>
    private void RememberActors(bool objectsChanged)
    {
        _present.Clear();
        _absent.Clear();
        _waiting.Clear();
        _undecided.Clear();

        foreach (var (_, armature) in Armatures)
        {
            if (!_objectManager.TryGetValue(armature.ActorIdentifier, out var data) || data.Objects.Count == 0)
            {
                armature.Bindings = [];
                _absent.Add((armature, !_objectManager.ContainsKey(armature.ActorIdentifier)));
                continue;
            }

            UpdateBindings(armature, data.Objects, objectsChanged);
        }

        foreach (var (identifier, data) in _objectManager.All)
        {
            if (data.Objects == null || data.Objects.Count == 0)
                continue;

            if (Armatures.TryGetValue(identifier, out var armature) && armature.Bindings.Length > 0)
                _present.Add((armature, data.Objects));
            else if (identifier.Type == IdentifierType.Special)
                _undecided.Add((identifier, data.Objects));
            else if (!IsAnyRendered(data.Objects) && _profileManager.GetFirstEnabledProfileByActor(identifier) != null)
                _waiting.Add(data.Objects);
        }

        foreach (var index in _movementTargetIndices)
            _movementTargets[index] = default;
        _movementTargetIndices.Clear();

        foreach (var (armature, _) in _present)
        {
            if (!armature.IsBuilt || armature.Plan.RootTransform == null)
                continue;

            foreach (var binding in armature.Bindings)
            {
                var index = binding.Actor.AsObject->ObjectIndex;
                if (index >= _movementTargets.Length)
                    continue;

                _movementTargets[index] = new MovementTarget
                {
                    Address = binding.Actor.Address,
                    EntityId = binding.Actor.AsObject->EntityId,
                    Armature = armature
                };
                _movementTargetIndices.Add(index);
            }
        }
    }

    private static void UpdateBindings(Armature armature, List<Actor> objects, bool objectsChanged)
    {
        var old = armature.Bindings;
        var isSame = old.Length == objects.Count;
        for (var i = 0; isSame && i < old.Length; ++i)
            isSame = old[i].Actor == objects[i];

        if (!isSame)
        {
            var bindings = new ActorBinding[objects.Count];
            for (var i = 0; i < bindings.Length; ++i)
                bindings[i] = Array.Find(old, x => x.Actor == objects[i]) ?? new ActorBinding(objects[i]);
            armature.Bindings = bindings;
        }

        //depends on the identity of the actor, which can only be different after the object table changed
        if (!objectsChanged)
            return;

        foreach (var binding in armature.Bindings)
            binding.HasScalableRoot = null;
    }

    private static bool IsAnyRendered(List<Actor> objects)
    {
        foreach (var actor in objects)
        {
            if (actor.IsRenderedByGame())
                return true;
        }

        return false;
    }

    /// <summary>
    /// Looks at all armatures and all actors
    /// </summary>
    private void FullRefresh(DateTime currentTime)
    {
        var armatureExpirationDateTime = currentTime.AddSeconds(-30);
        foreach (var kvPair in Armatures.ToList())
        {
            var armature = kvPair.Value;
            //Only remove armatures which haven't been seen for a while
            //But remove armatures of special actors (like examine screen) right away
            if (!_objectManager.ContainsKey(kvPair.Value.ActorIdentifier) &&
                (armature.LastSeen <= armatureExpirationDateTime || armature.ActorIdentifier.Type == IdentifierType.Special))
            {
                _logger.Debug($"Removing armature {armature} because {kvPair.Key.IncognitoDebug()} is gone");
                RemoveArmature(armature, ArmatureChanged.DeletionReason.Gone);

                continue;
            }

            //armature is considered visible if 1 or less seconds passed since last time we've seen the actor
            armature.IsVisible = armature.LastSeen.AddSeconds(1) >= currentTime;
        }

        foreach (var obj in _objectManager.All)
        {
            var actorIdentifier = obj.Key;

            //warn: in cutscenes the game creates a copy of your character and object #0,
            //so we need to check if there is at least one object being rendered
            if (obj.Value.Objects == null || obj.Value.Objects.Count == 0 || !IsAnyRendered(obj.Value.Objects))
                continue;

            if (!Armatures.TryGetValue(actorIdentifier, out var armature))
            {
                var activeProfile = _profileManager.GetFirstEnabledProfileByActor(actorIdentifier);
                if (activeProfile == null)
                    continue;

                actorIdentifier = actorIdentifier.CreatePermanent();

                var newArm = new Armature(actorIdentifier, activeProfile);
                TryLinkSkeleton(newArm);
                Armatures.Add(actorIdentifier, newArm);
                _logger.Debug($"Added '{newArm}' for {actorIdentifier.IncognitoDebug()} to cache");
                _event.Invoke(new ArmatureChanged.Arguments(ArmatureChanged.Type.Created, newArm, activeProfile));

                continue;
            }

            armature.UpdateLastSeen(currentTime);

            if (armature.IsPendingProfileRebind)
            {
                _logger.Debug($"Armature {armature} is pending profile/bone rebind, rebinding...");
                armature.IsPendingProfileRebind = false;

                var activeProfile = _profileManager.GetFirstEnabledProfileByActor(actorIdentifier);
                Profile? oldProfile = armature.Profile;
                bool profileChange = activeProfile != armature.Profile;
                bool oldHadRoot = oldProfile.Templates.Any(x => x.Bones.ContainsKey("n_root"));
                bool newHasRoot = activeProfile?.Templates.Any(x => x.Bones.ContainsKey("n_root")) ?? false;

                if (profileChange)
                {
                    if (activeProfile == null)
                    {
                        _logger.Debug($"Removing armature {armature} because it doesn't have any active profiles");
                        RemoveArmature(armature, ArmatureChanged.DeletionReason.NoActiveProfiles);

                        if (oldHadRoot && obj.Value.Objects != null)
                        {
                            //Reset root translation
                            foreach (var actor in obj.Value.Objects)
                                ApplyRootTranslation(armature, actor, true);
                        }

                        continue;
                    }

                    armature.Profile.Armatures.Remove(armature);
                    armature.Profile = activeProfile;
                    activeProfile.Armatures.Add(armature);
                }

                armature.RebuildBoneTemplateBinding();

                //warn: might be a bit of a performance hit on profiles with a lot of templates/bones
                //warn: this must be done after RebuildBoneTemplateBinding or it will not work
                if (oldHadRoot && (!profileChange || !newHasRoot))
                {
                    _logger.Debug($"Resetting root transform for {armature} because new profile doesn't have root edits");

                    if (obj.Value.Objects != null)
                    {
                        foreach (var actor in obj.Value.Objects)
                        {
                            if (_emoteService.IsSitting(actor))
                            {
                                _logger.Debug($"Skipping root reset for sitting actor {actor.Utf8Name}");
                                continue;
                            }

                            _logger.Debug($"Resetting root for {actor.Utf8Name}");
                            ApplyRootTranslation(armature, actor, true);
                        }
                    }
                }

                _event.Invoke(new ArmatureChanged.Arguments(ArmatureChanged.Type.Updated, armature, (activeProfile, oldProfile)));
            }

            //Needed because:
            //* Skeleton sometimes appears to be not ready when armature is created
            //* We want to keep armature up to date with any character skeleton changes
            TryLinkSkeleton(armature);
        }
    }

    private void ApplyArmatureTransforms()
    {
        var frozen = new FrozenParts();
        var isMovementHookNeeded = false;

        foreach (var (armature, _) in _present)
        {
            if (!armature.IsBuilt || !armature.IsVisible)
                continue;

            var plan = armature.Plan;
            plan.Refresh();

            var movesRoot = plan.RootTransform is { } root && !IsZero(root.Translation);
            isMovementHookNeeded |= movesRoot;

            foreach (var binding in armature.Bindings)
            {
                binding.Apply(plan, frozen, _hasScalableRoot);

                if (plan.RootTransform == null)
                    continue;

                var index = binding.Actor.AsObject->ObjectIndex;
                if (!_objectMovementFlagsArr[index])
                {
                    //todo: ApplyRootTranslation causes character flashing in gpose
                    //research if this can be fixed without breaking this functionality
                    if (_gposeService.IsInGPose)
                        continue;

                    ApplyRootTranslation(armature, binding.Actor);
                }
                else
                    _objectMovementFlagsArr[index] = false;
            }
        }

        IsMovementHookNeeded = isMovementHookNeeded;
    }

    /// <summary>
    /// Returns whether or not a link can be established between the armature and an in-game object.
    /// If unbuilt, the armature will be rebuilded.
    /// </summary>
    private bool TryLinkSkeleton(Armature armature)
    {
        if (!_objectManager.ContainsKey(armature.ActorIdentifier))
            return false;

        //we assume that all other objects are a copy of object #0
        LinkSkeleton(armature, _objectManager[armature.ActorIdentifier].Objects[0]);

        return true;
    }

    private void LinkSkeleton(Armature armature, Actor actor)
    {
        var cBase = actor.Model.AsCharacterBase;
        if (armature.IsBuilt && (cBase == null || armature.Watch.IsSame(cBase)))
            return;

        if (!armature.IsBuilt || armature.IsSkeletonUpdated(cBase))
        {
            _logger.Debug($"Skeleton for actor #{actor.AsObject->ObjectIndex} tied to \"{armature}\" has changed");
            armature.RebuildSkeleton(cBase);

            //the root edit could have been bound for the first time
            _forceFullRefresh = true;
        }

        if (cBase != null && armature.IsBuilt)
            armature.Watch.Remember(cBase, armature);
    }

    /// <summary>
    /// Apply root bone translation. If reset = true then this will forcibly reset translation to in-game value.
    /// </summary>
    private void ApplyRootTranslation(Armature arm, Actor actor, bool reset = false)
    {
        //I'm honestly not sure if we should or even can check if cBase->DrawObject or cBase->DrawObject.Object is a valid object
        //So for now let's assume we don't need to check for that

        //2024/11/21: we no longer check cBase->DrawObject.IsVisible here so we can set object position in render hook.

        var cBase = actor.Model.AsCharacterBase;
        if (cBase != null)
        {
            if (reset)
            {
                cBase->DrawObject.Object.Position = actor.AsObject->Position;
                return;
            }

            var rootBoneTransform = arm.Plan.RootTransform;
            if (rootBoneTransform == null || IsZero(rootBoneTransform.Translation))
                return;

            //Reset position so we don't fly away
            cBase->DrawObject.Object.Position = actor.AsObject->Position;

            var newPosition = new FFXIVClientStructs.FFXIV.Common.Math.Vector3
            {
                X = cBase->DrawObject.Object.Position.X + rootBoneTransform.Translation.X,
                Y = cBase->DrawObject.Object.Position.Y + rootBoneTransform.Translation.Y,
                Z = cBase->DrawObject.Object.Position.Z + rootBoneTransform.Translation.Z
            };

            cBase->DrawObject.Object.Position = newPosition;
        }
    }

    private static bool IsZero(Vector3 translation)
        => translation.IsApproximately(Vector3.Zero, 0.00001f);

    private void RemoveArmature(Armature armature, ArmatureChanged.DeletionReason reason)
    {
        armature.Profile.Armatures.Remove(armature);
        Armatures.Remove(armature.ActorIdentifier);
        _logger.Debug($"Armature {armature} removed from cache");

        _event.Invoke(new ArmatureChanged.Arguments(ArmatureChanged.Type.Deleted, armature, reason));
    }

    private void OnTemplateChange(in TemplateChanged.Arguments args)
    {
        //somebody without an armature could have gotten a profile by this
        Armature.AnyRebindRequested = true;

        var (type, template, arg3) = args;
        if (type is not TemplateChanged.Type.NewBone &&
            type is not TemplateChanged.Type.DeletedBone &&
            type is not TemplateChanged.Type.EditorCharacterChanged &&
            type is not TemplateChanged.Type.EditorEnabled &&
            type is not TemplateChanged.Type.EditorDisabled)
            return;

        if (type == TemplateChanged.Type.NewBone ||
            type == TemplateChanged.Type.DeletedBone) //type == TemplateChanged.Type.EditorCharacterChanged?
        {
            //In case a lot of events are triggered at the same time for the same template this should limit the amount of times bindings are unneccessary rebuilt
            _framework.RegisterImportant($"TemplateRebuild @ {template.UniqueId}", () =>
            {
                foreach (var profile in _profileManager.GetProfilesUsingTemplate(template))
                {
                    _logger.Debug($"ArmatureManager.OnTemplateChange New/Deleted bone or character changed: {type}, template: {template.Name.Incognify()}, profile: {profile.Name.Incognify()}->{profile.Enabled}->{profile.Armatures.Count} armatures");
                    if (!profile.Enabled || profile.Armatures.Count == 0)
                        continue;

                    profile.Armatures.ForEach(x => x.IsPendingProfileRebind = true);
                }
            });

            return;
        }

        if (type == TemplateChanged.Type.EditorCharacterChanged)
        {
            (var character, var profile) = ((ActorIdentifier, Profile))arg3;

            foreach (var armature in GetArmaturesForCharacter(character))
            {
                armature.IsPendingProfileRebind = true;
                _logger.Debug($"ArmatureManager.OnTemplateChange Editor profile character name changed, armature rebind scheduled: {type}, {armature}");
            }

            if (profile.Armatures.Count == 0)
                return;

            //Rebuild armatures for previous character
            foreach (var armature in profile.Armatures)
                armature.IsPendingProfileRebind = true;

            _logger.Debug($"ArmatureManager.OnTemplateChange Editor profile character name changed, armature rebind scheduled: {type}, profile: {profile.Name.Incognify()}->{profile.Enabled}, new name: {character.Incognito(null)}");

            return;
        }

        if (type == TemplateChanged.Type.EditorEnabled ||
            type == TemplateChanged.Type.EditorDisabled)
        {
            ActorIdentifier actor;
            bool hasChanges;

            if (type == TemplateChanged.Type.EditorEnabled)
                actor = (ActorIdentifier)arg3;
            else
                (actor, hasChanges) = ((ActorIdentifier, bool))arg3;

            foreach (var armature in GetArmaturesForCharacter(actor))
            {
                armature.IsPendingProfileRebind = true;
                _logger.Debug($"ArmatureManager.OnTemplateChange template editor enabled/disabled: {type}, pending profile set for {armature}");
            }

            return;
        }
    }

    private void OnProfileChange(in ProfileChanged.Arguments args)
    {
        Armature.AnyRebindRequested = true;

        var (type, profile, arg3) = args;
        if (type is not ProfileChanged.Type.AddedTemplate &&
            type is not ProfileChanged.Type.RemovedTemplate &&
            type is not ProfileChanged.Type.EnabledTemplate &&
            type is not ProfileChanged.Type.DisabledTemplate &&
            type is not ProfileChanged.Type.MovedTemplate &&
            type is not ProfileChanged.Type.ChangedTemplate &&
            type is not ProfileChanged.Type.Toggled &&
            type is not ProfileChanged.Type.Deleted &&
            type is not ProfileChanged.Type.TemporaryProfileAdded &&
            type is not ProfileChanged.Type.TemporaryProfileDeleted &&
            type is not ProfileChanged.Type.AddedCharacter &&
            type is not ProfileChanged.Type.RemovedCharacter &&
            type is not ProfileChanged.Type.PriorityChanged &&
            type is not ProfileChanged.Type.ChangedDefaultProfile &&
            type is not ProfileChanged.Type.ChangedDefaultLocalPlayerProfile)
            return;

        if (type == ProfileChanged.Type.ChangedDefaultProfile || type == ProfileChanged.Type.ChangedDefaultLocalPlayerProfile)
        {
            var oldProfile = (Profile?)arg3;

            if (oldProfile == null || oldProfile.Armatures.Count == 0)
                return;

            foreach (var armature in oldProfile.Armatures)
                armature.IsPendingProfileRebind = true;

            _logger.Debug($"ArmatureManager.OnProfileChange Profile no longer default/default for local player, armatures rebind scheduled: {type}, old profile: {oldProfile.Name.Incognify()}->{oldProfile.Enabled}");

            return;
        }

        if (profile == null)
        {
            _logger.Error($"ArmatureManager.OnProfileChange Invalid input for event: {type}, profile is null.");
            return;
        }

        if (type == ProfileChanged.Type.PriorityChanged)
        {
            if (!profile.Enabled)
                return;

            foreach (var character in profile.Characters)
            {
                if (!character.IsValid)
                    continue;

                foreach (var armature in GetArmaturesForCharacter(character))
                {
                    armature.IsPendingProfileRebind = true;
                    _logger.Debug($"ArmatureManager.OnProfileChange profile {profile} priority changed, planning rebind for armature {armature}");
                }
            }

            return;
        }

        if (type == ProfileChanged.Type.Toggled)
        {
            if (!profile.Enabled && profile.Armatures.Count == 0)
                return;

            if (profile == _profileManager.DefaultProfile ||
                profile == _profileManager.DefaultLocalPlayerProfile)
            {
                foreach (var kvPair in Armatures)
                {
                    var armature = kvPair.Value;
                    if (armature.Profile == _profileManager.DefaultProfile || //not the best solution but w/e
                        armature.Profile == _profileManager.DefaultLocalPlayerProfile)
                        armature.IsPendingProfileRebind = true;

                    _logger.Debug($"ArmatureManager.OnProfileChange default/default local player profile toggled, planning rebind for armature {armature}");
                }

                return;
            }

            foreach (var character in profile.Characters)
            {
                if (!character.IsValid)
                    continue;

                foreach (var armature in GetArmaturesForCharacter(character))
                {
                    armature.IsPendingProfileRebind = true;
                    _logger.Debug($"ArmatureManager.OnProfileChange profile {profile} toggled, planning rebind for armature {armature}");
                }
            }

            return;
        }

        if (type == ProfileChanged.Type.TemporaryProfileAdded)
        {
            foreach (var character in profile.Characters)
            {
                if (!character.IsValid || !Armatures.ContainsKey(character))
                    continue;

                var armature = Armatures[character];

                if (armature.Profile == profile)
                    return;

                armature.UpdateLastSeen();

                armature.IsPendingProfileRebind = true;
            }

            _logger.Debug($"ArmatureManager.OnProfileChange TemporaryProfileAdded, calling rebind for existing armature: {type}, data payload: {arg3?.ToString()}, profile: {profile.Name.Incognify()}->{profile.Enabled}");

            return;
        }

        if (type == ProfileChanged.Type.AddedCharacter ||
            type == ProfileChanged.Type.RemovedCharacter)
        {
            if (arg3 == null)
                throw new InvalidOperationException("AddedCharacter/RemovedCharacter must supply actor identifier as an argument");

            ActorIdentifier actorIdentifier = (ActorIdentifier)arg3;
            if (!actorIdentifier.IsValid)
                return;

            foreach (var armature in GetArmaturesForCharacter(actorIdentifier))
                armature.IsPendingProfileRebind = true;

            _logger.Debug($"ArmatureManager.OnProfileChange AC/RC, armature rebind scheduled: {type}, data payload: {arg3?.ToString()?.Incognify()}, profile: {profile.Name.Incognify()}->{profile.Enabled}");

            return;
        }

        if (type == ProfileChanged.Type.Deleted ||
            type == ProfileChanged.Type.TemporaryProfileDeleted)
        {
            if (profile.Armatures.Count == 0)
                return;

            foreach (var armature in profile.Armatures)
            {
                if (type == ProfileChanged.Type.TemporaryProfileDeleted)
                    armature.UpdateLastSeen(); //just to be safe

                armature.IsPendingProfileRebind = true;
            }

            _logger.Debug($"ArmatureManager.OnProfileChange DEL/TPD, armature rebind scheduled: {type}, data payload: {arg3?.ToString()?.Incognify()}, profile: {profile.Name.Incognify()}->{profile.Enabled}");

            return;
        }

        //todo: shouldn't happen, but happens sometimes? I think?
        if (profile.Armatures.Count == 0)
            return;

        _logger.Debug($"ArmatureManager.OnProfileChange Added/Deleted/Moved/Changed template: {type}, data payload: {arg3?.ToString()}, profile: {profile.Name}->{profile.Enabled}->{profile.Armatures.Count} armatures");

        profile!.Armatures.ForEach(x => x.IsPendingProfileRebind = true);
    }

    /// <summary>
    /// Warn: should not be used for temporary profiles as this limits search for Type = Owned to things owned by local player.
    /// </summary>
    private IEnumerable<Armature> GetArmaturesForCharacter(ActorIdentifier actorIdentifier)
    {
        foreach (var kvPair in Armatures)
        {
            (var armatureActorIdentifier, _) = _gameObjectService.GetTrueActorForSpecialTypeActor(kvPair.Key);

            if (actorIdentifier.IsValid && armatureActorIdentifier.MatchesIgnoringOwnership(actorIdentifier) &&
                (armatureActorIdentifier.Type != IdentifierType.Owned || armatureActorIdentifier.IsOwnedByLocalPlayer()))
                yield return kvPair.Value;
        }
    }
}