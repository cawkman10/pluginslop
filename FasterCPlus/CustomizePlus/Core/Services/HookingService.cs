using CustomizePlus.Armatures.Services;
using CustomizePlus.Configuration.Data;
using CustomizePlus.Core.Data;
using CustomizePlus.Game.Services;
using CustomizePlus.Profiles;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using Penumbra.GameData.Interop;
using System.Runtime.InteropServices;

namespace CustomizePlus.Core.Services;

public class HookingService : IDisposable
{
    private readonly PluginConfiguration _configuration;
    private readonly ISigScanner _sigScanner;
    private readonly IGameInteropProvider _hooker;
    private readonly ProfileManager _profileManager;
    private readonly ArmatureManager _armatureManager;
    private readonly GameStateService _gameStateService;
    private readonly Logger _logger;

    private Hook<RenderDelegate>? _renderManagerHook;
    private Hook<GameObjectMovementDelegate>? _gameObjectMovementHook;

    private delegate nint RenderDelegate(nint a1, nint a2, nint a3, int a4);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate void GameObjectMovementDelegate(nint gameObject);

    /// <summary>
    /// How many frames the movement hook stays enabled after it was last needed.
    /// </summary>
    private const int MovementHookIdleFrames = 600;
    private int _movementHookIdleFrames;

    public bool RenderHookFailed { get; private set; }
    public bool MovementHookFailed { get; private set; }

    public HookingService(
        PluginConfiguration configuration,
        ISigScanner sigScanner,
        IGameInteropProvider hooker,
        ProfileManager profileManager,
        ArmatureManager armatureManager,
        GameStateService gameStateService,
        Logger logger)
    {
        _configuration = configuration;
        _sigScanner = sigScanner;
        _hooker = hooker;
        _profileManager = profileManager;
        _armatureManager = armatureManager;
        _gameStateService = gameStateService;
        _logger = logger;

        ReloadHooks();
    }

    public void Dispose()
    {
        _gameObjectMovementHook?.Disable();
        _gameObjectMovementHook?.Dispose();

        _renderManagerHook?.Disable();
        _renderManagerHook?.Dispose();
    }

    public void ReloadHooks()
    {
        RenderHookFailed = false;
        MovementHookFailed = false;

        try
        {
            if (_configuration.PluginEnabled)
            {
                if (_renderManagerHook == null)
                {
                    var renderAddress = _sigScanner.ScanText(Constants.RenderHookAddress);
                    _renderManagerHook = _hooker.HookFromAddress<RenderDelegate>(renderAddress, OnRender);
                    _logger.Debug("Render hook established");
                }

                if (_gameObjectMovementHook == null)
                {
                    var movementAddress = _sigScanner.ScanText(Constants.MovementHookAddress);
                    _gameObjectMovementHook = _hooker.HookFromAddress<GameObjectMovementDelegate>(movementAddress, OnGameObjectMove);
                    _logger.Debug("Movement hook established");
                }


                _logger.Debug("Hooking render manager");
                _renderManagerHook.Enable();

                //the movement hook is enabled by UpdateMovementHook as soon as somebody has a changed root position
            }
            else
            {
                _logger.Debug("Unhooking...");
                _renderManagerHook?.Disable();
                _gameObjectMovementHook?.Disable();
            }
        }
        catch (Exception e)
        {
            _logger.Error($"Failed to hook into the game: {e}");
            RenderHookFailed = true;
            MovementHookFailed = true;
            throw;
        }
    }

    private nint OnRender(nint a1, nint a2, nint a3, int a4)
    {
        if (_renderManagerHook == null)
        {
            throw new Exception();
        }

        try
        {
            _armatureManager.OnRender();
            UpdateMovementHook();
        }
        catch (Exception e)
        {
            RenderHookFailed = true;
            _logger.Error($"Error in FasterC+ render hook {e}");
            _renderManagerHook?.Disable();
        }

        return _renderManagerHook!.Original(a1, a2, a3, a4);
    }

    /// <summary>
    /// The game calls the movement function for every single object that moves, so only listen to it while there is a use for it.
    /// </summary>
    private void UpdateMovementHook()
    {
        if (_gameObjectMovementHook == null || MovementHookFailed)
            return;

        if (_armatureManager.IsMovementHookNeeded)
        {
            _movementHookIdleFrames = 0;
            if (!_gameObjectMovementHook.IsEnabled)
                _gameObjectMovementHook.Enable();
        }
        else if (_gameObjectMovementHook.IsEnabled && ++_movementHookIdleFrames > MovementHookIdleFrames)
        {
            _gameObjectMovementHook.Disable();
        }
    }

    private unsafe void OnGameObjectMove(nint gameObjectPtr)
    {
        if (_gameObjectMovementHook == null)
        {
            throw new Exception();
        }

        // Call the original function.
        _gameObjectMovementHook.Original(gameObjectPtr);

        // If GPose and a 3rd-party posing service are active simultneously, abort
        if (_gameStateService.GameInPosingMode())
            return;

        try
        {
            var actor = (Actor)gameObjectPtr;
            if (actor.Valid)
                _armatureManager.OnGameObjectMove((Actor)gameObjectPtr);
        }
        catch (Exception ex)
        {
            MovementHookFailed = true;
            _logger.Error($"Exception in FasterC+ movement hook: {ex}");
            _gameObjectMovementHook?.Disable();
        }
    }
}
