using CustomizePlus.Api;
using CustomizePlus.Armatures.Data;
using CustomizePlus.Configuration.Data;
using CustomizePlus.Core;
using CustomizePlus.Core.Helpers;
using CustomizePlus.Core.Services;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using ECommonsLite;
using Penumbra.GameData.Actors;

namespace CustomizePlus;

public sealed class CustomizePlus : IDalamudPlugin
{
    private readonly ServiceManager _services;

    public static readonly MainLogger Logger = new("CustomizePlus"); //for loggin in static classes/methods
    public static MessageService Messager { get; private set; } = null!;

    public CustomizePlus(IDalamudPluginInterface pluginInterface, INotificationManager notificationManager, IChatGui chatGui)
    {
        //both would change the same bones and answer the same requests from other plugins
        //this plugin itself does not count as loaded before its constructor is done
        if (pluginInterface.InstalledPlugins.Any(x => x.InternalName == pluginInterface.InternalName && x.IsLoaded))
        {
            const string message = "The original Customize+ is still on, so FasterC+ didn't start. Delete the original in the plugin installer, then turn FasterC+ on. Your profiles and settings stay.";

            //dalamud only keeps the notification for a few seconds once loading has failed, the chat message stays
            notificationManager.AddNotification(new Dalamud.Interface.ImGuiNotification.Notification
            {
                Title = "FasterC+",
                MinimizedText = "Turn off the original Customize+ first",
                Content = message,
                Type = NotificationType.Error,
                InitialDuration = TimeSpan.FromSeconds(30),
            });
            chatGui.PrintError(message, "FasterC+");

            throw new InvalidOperationException(message);
        }

        try
        {
            ECommonsLiteMain.Init(pluginInterface, this);
            InteropAlloc.Init();

            _services = ServiceManagerBuilder.CreateProvider(pluginInterface, Logger);
            Messager = _services.GetService<MessageService>();
            foreach (var _ in _services.GetServicesImplementing<IHookService>())
                ;
            _ = _services.GetService<ImSharpDalamudContext>();
            _services.EnsureRequiredServices();

            _services.GetService<PluginConfiguration>(); //initialize early

            _services.GetService<IpcHandler>().Initialize();
            _services.GetService<PcpService>();
            _services.GetService<ActorManager>(); //needs to be initialized early for config to be read properly

            _services.GetService<UserNotifierService>();
            _services.GetService<CustomizePlusIpc>();
            _services.GetService<CPlusWindowSystem>();
            _services.GetService<CommandService>();

            Logger.Information($"FasterC+ {VersionHelper.Version}, unofficial and based on Customize+ ({ThisAssembly.Git.Commit}+{ThisAssembly.Git.Sha}) [FantasiaPlus] started");

            if (!VersionHelper.IsTrustedBuild(pluginInterface)) //for the love of god don't be an asshole and never delete this.
                Logger.Fatal($"This is not a trusted build of Customize+. This build is installed from: {VersionHelper.GetInstallationSource(pluginInterface)}. Internal name: ({pluginInterface.Manifest.InternalName})");
        }
        catch (Exception ex)
        {
            Logger.Error($"Error instantiating plugin: {ex}");

            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        _services?.Dispose();

        ECommonsLiteMain.Dispose();
    }
}