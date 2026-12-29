using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Controls;
using Playnite.SDK;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;
using Playnite.SDK.Events;
using VnManager.PlayniteInstallation.Configuration;
using VnManager.PlayniteInstallation.Importing;
using VnManager.PlaynitePlugin.Importing;
using VnManager.PlaynitePlugin.Installation;
using VnManager.PlaynitePlugin.Launching;
using VnManager.PlaynitePlugin.Settings;

namespace VnManager.PlaynitePlugin;

public sealed class VnManagerPlugin : GenericPlugin
{
    private readonly ILogger _logger = LogManager.GetLogger(nameof(VnManagerPlugin));
    private readonly PluginInstallWorkflowCoordinator _installCoordinator;
    private AutomaticArchiveImport _automaticImport;
    public override Guid Id => Guid.Parse("0e1b3f2c-56f4-4eaf-bb7b-7f2c02aa5c5a");

    public VnManagerPlugin(IPlayniteAPI api) : base(api)
    {
        InstallPrivateAssemblyResolver();
        Properties = new GenericPluginProperties { HasSettings = true };
        var transportRoot = GetOrchestratorPath("Transport");
        var orchestratorPath = Path.Combine(GetPluginUserDataPath(), "VNInstallOrchestrator.exe");
        _installCoordinator = new PluginInstallWorkflowCoordinator(api, transportRoot, orchestratorPath);
    }

    private static void InstallPrivateAssemblyResolver()
    {
        var extensionDirectory = Path.GetDirectoryName(typeof(VnManagerPlugin).Assembly.Location);
        if (string.IsNullOrWhiteSpace(extensionDirectory))
        {
            return;
        }

        AppDomain.CurrentDomain.AssemblyResolve += (_, args) =>
        {
            var requestedAssembly = new AssemblyName(args.Name);
            var candidatePath = Path.Combine(extensionDirectory, requestedAssembly.Name + ".dll");
            if (!File.Exists(candidatePath))
            {
                return null;
            }

            try
            {
                return Assembly.LoadFrom(candidatePath);
            }
            catch (BadImageFormatException)
            {
                return null;
            }
        };
    }

    public override IEnumerable<InstallController> GetInstallActions(GetInstallActionsArgs args)
    {
        if (_installCoordinator.IsEligible(args.Game))
        {
            yield return new OrchestratorInstallController(args.Game, _installCoordinator);
        }
    }

    public override IEnumerable<MainMenuItem> GetMainMenuItems(GetMainMenuItemsArgs args)
    {
        yield return CreateMainMenuItem("Importar arquivos...", () => RunArchiveImport(ArchiveImportMode.Import));
        yield return CreateMainMenuItem("Atualizar caminhos...", () => RunArchiveImport(ArchiveImportMode.UpdatePaths));
        yield return CreateMainMenuItem("Configurações...", () => PlayniteApi.MainView.OpenPluginSettings(Id));
    }

    public override ISettings GetSettings(bool firstRunSettings) => new VnManagerSettings(
        new PluginConfigurationStore(
            GetOrchestratorPath("Settings", ConfigurationFiles.Settings),
            Path.Combine(GetPluginUserDataPath(), "Configuration")),
        IsInstallerRunning,
        new PlayniteSettingsPrompts(PlayniteApi),
        new WindowsVirtualDriveSystem(),
        LoadUserSettings,
        SavePluginSettings,
        new LogFolder(GetPluginUserDataPath(), "vnmanager"),
        new LogFolder(GetOrchestratorPath("Logs"), "orchestrator"),
        _logger);

    public override UserControl GetSettingsView(bool firstRunView) => new VnManagerSettingsView();

    private static string GetOrchestratorPath(params string[] names) => Path.Combine(
        [Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VNOrchestrator", .. names]);

    private static bool IsInstallerRunning()
    {
        var processes = Process.GetProcessesByName("VNInstallOrchestrator");
        foreach (var process in processes) process.Dispose();
        return processes.Length > 0;
    }

    private static MainMenuItem CreateMainMenuItem(string description, Action action) => new()
    {
        Description = description,
        MenuSection = "@VN Manager",
        Action = _ => action()
    };

    private void RunArchiveImport(ArchiveImportMode mode) => new ArchiveImportCommand(
        PlayniteApi,
        _logger,
        CreateImportedArchiveStore(),
        () => LoadUserSettings().ToImportOptions(),
        options =>
        {
            var settings = LoadUserSettings();
            settings.SetImportOptions(options);
            SavePluginSettings(settings);
        }).Run(mode);

    private VnManagerUserSettings LoadUserSettings() => LoadPluginSettings<VnManagerUserSettings>() ?? new VnManagerUserSettings();

    private void NotifyImport(string message, bool isProblem) => PlayniteApi.Notifications.Add(
        isProblem ? "VNManagerImportProblem" : "VNManagerImport",
        message,
        isProblem ? NotificationType.Error : NotificationType.Info);

    private ImportedArchiveStore CreateImportedArchiveStore() =>
        new(Path.Combine(GetPluginUserDataPath(), "imported-archives.json"));

    public override IEnumerable<GameMenuItem> GetGameMenuItems(GetGameMenuItemsArgs args)
    {
        if (args.Games?.Count != 1 || !_installCoordinator.HasPendingPreparation(args.Games[0].Id)) yield break;
        var gameId = args.Games[0].Id;
        yield return new GameMenuItem
        {
            Description = PluginInstallWorkflowCoordinator.CancelPreparationMenuDescription,
            Action = _ => _installCoordinator.CancelPendingPreparation(gameId)
        };
    }

    public override void OnApplicationStarted(OnApplicationStartedEventArgs args)
    {
        _installCoordinator.StartResultSynchronization();
        _automaticImport = new AutomaticArchiveImport(
            new PlayniteUiDispatcher(PlayniteApi),
            new PlayniteArchiveGameLibrary(PlayniteApi),
            CreateImportedArchiveStore(),
            NotifyImport,
            _logger);
        _ = _automaticImport.Start(LoadUserSettings());
    }

    public override void OnApplicationStopped(OnApplicationStoppedEventArgs args)
    {
        _automaticImport?.Dispose();
        _installCoordinator.Dispose();
    }

    public override IEnumerable<PlayController> GetPlayActions(GetPlayActionsArgs args)
    {
        _logger.Debug($"Evaluating dynamic Play Action for game '{SupervisorPlayAction.ToSingleLine(args.Game.Name)}' ({args.Game.Id}).");
        var launcherName = SupervisorPlayAction.FindLauncherName(
            args.Game.Features?.Select(feature => feature.Name) ?? Enumerable.Empty<string>());
        if (launcherName is null)
        {
            _logger.Debug("No [Launcher] feature found; no action injected.");
            yield break;
        }

        // Only File actions provide the game executable; Script actions are not launch sources.
        var action = SupervisorPlayAction.FindFileAction(
            args.Game.GameActions ?? Enumerable.Empty<GameAction>());
        if (action is null)
        {
            _logger.Warn($"Launcher feature found but no File action exists for '{SupervisorPlayAction.ToSingleLine(args.Game.Name)}'.");
            yield break;
        }

        var supervisor = Path.Combine(GetPluginUserDataPath(), "LauncherSupervisor.exe");
        if (!File.Exists(supervisor))
        {
            _logger.Error("LauncherSupervisor não encontrado. Instale o conteúdo completo da pasta de saída do plugin.");
            yield break;
        }

        action = PlayniteApi.ExpandGameVariables(args.Game, action);
        var supervisorArguments = SupervisorPlayAction.BuildArguments(action.Path, launcherName, action.Arguments);

        _logger.Info(SupervisorPlayAction.BuildDiagnosticMessage(
            args.Game.Id,
            args.Game.Name,
            launcherName,
            action.Path,
            action.Arguments));

        yield return new AutomaticPlayController(args.Game)
        {
            Name = "VNManager",
            Type = AutomaticPlayActionType.File,
            Path = supervisor,
            Arguments = supervisorArguments,
            WorkingDir = Path.GetDirectoryName(supervisor),
            TrackingMode = TrackingMode.Process
        };
    }
}

internal sealed class OrchestratorInstallController : InstallController
{
    private readonly PluginInstallWorkflowCoordinator coordinator;

    public OrchestratorInstallController(Game game, PluginInstallWorkflowCoordinator coordinator) : base(game)
    {
        this.coordinator = coordinator;
        Name = "VN Orchestrator";
    }

    public override void Install(InstallActionArgs args)
    {
        coordinator.Dispatch(Game, Complete, Cancel);
    }

    private void Complete(string installationDirectory) => InvokeOnInstalled(new GameInstalledEventArgs(new GameInstallationData { InstallDirectory = installationDirectory }));

    private void Cancel() => InvokeOnInstallationCancelled(new GameInstallationCancelledEventArgs());
}
