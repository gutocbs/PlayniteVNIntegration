using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Playnite.SDK;
using VnManager.PlayniteInstallation.Importing;

namespace VnManager.PlaynitePlugin.Importing;

/// <summary>Runs an import or a path update from the options window to the final summary.</summary>
internal sealed class ArchiveImportCommand(
    IPlayniteAPI api,
    ILogger logger,
    ImportedArchiveStore importedArchives,
    VnManagerUserSettingsStore userSettings)
{
    public void Run(ArchiveImportMode mode)
    {
        var title = ArchiveImportDialog.GetTitle(mode);
        VnManagerUserSettings settings;
        try
        {
            settings = userSettings.Load(out var wasRecreated);
            if (wasRecreated)
            {
                logger.Warn($"Corrupted settings were replaced by the default values. File='{VnManagerUserSettingsStore.FileName}'.");
                api.Dialogs.ShowMessage($"Atenção: {VnManagerUserSettingsStore.RecreatedMessage}", title);
            }
        }
        catch (Exception exception)
        {
            LogFailure(mode, "settings", VnManagerUserSettingsStore.FileName, exception, api.Paths.ExtensionsDataPath);
            api.Dialogs.ShowErrorMessage("Não foi possível ler o arquivo de configuração config.json. Consulte extensions.log.", title);
            return;
        }

        var options = new ArchiveImportDialog(api).Show(mode, settings.ToImportOptions());
        if (options is null) return;

        settings.SetImportOptions(options);
        userSettings.Save(settings);
        var (search, failure) = Search(mode, options);
        if (failure is not null)
        {
            LogFailure(mode, "discovery", "none", failure, options.Folder);
            api.Dialogs.ShowMessage("Não foi possível ler a pasta. Consulte extensions.log.", title);
            return;
        }

        if (search is null) return;
        var discovery = search.Discovery;
        foreach (var archive in search.UnreadableArchives)
        {
            LogFailure(mode, "fingerprint", Path.GetFileName(archive.Key.InstallPath), archive.Value, options.Folder);
        }

        if (discovery.Candidates.Count == 0 && search.UnreadableArchives.Count == 0)
        {
            api.Dialogs.ShowMessage("Nenhum arquivo encontrado com as opções escolhidas.", title);
            return;
        }

        var service = new ArchiveImportService(
            new PlayniteArchiveGameLibrary(api),
            (candidate, exception) => LogFailure(mode, "candidate", Path.GetFileName(candidate.InstallPath), exception, options.Folder),
            ArchiveImportService.MayExist);
        string summary;
        try
        {
            using (api.Database.BufferedUpdate())
            {
                summary = mode == ArchiveImportMode.Import
                    ? Import(service, search)
                    : service.UpdatePaths(discovery).ToMessage();
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogFailure(mode, "imported-list", "imported-archives.json", exception, api.Paths.ExtensionsDataPath);
            summary = "Não foi possível ler a lista de arquivos importados. Consulte extensions.log.";
        }

        api.Dialogs.ShowMessage(summary, title);
    }

    private string Import(ArchiveImportService service, ArchiveSearchResult search)
    {
        var result = new ArchiveImportRun(service, importedArchives).Apply(search.Discovery, isManual: true);
        var message = (result.Summary with { Failed = result.Summary.Failed + search.UnreadableArchives.Count }).ToMessage();
        if (result.SaveFailure is null) return message;

        LogFailure(ArchiveImportMode.Import, "imported-list", "imported-archives.json", result.SaveFailure, api.Paths.ExtensionsDataPath);
        return message + "\n\nNão foi possível guardar a lista de arquivos importados. Consulte extensions.log.";
    }

    // The library is only changed after the search, so cancelling leaves it untouched.
    private (ArchiveSearchResult Search, Exception Failure) Search(ArchiveImportMode mode, ArchiveImportOptions options)
    {
        ArchiveSearchResult search = null;
        Exception failure = null;
        var progress = api.Dialogs.ActivateGlobalProgress(
            args =>
            {
                try
                {
                    search = mode == ArchiveImportMode.Import
                        ? ArchiveSearch.Run([options.Folder], options, args.CancelToken)
                        : new ArchiveSearchResult(ArchiveDiscovery.Find(options, args.CancelToken), new Dictionary<string, Exception>(), []);
                    failure = search.FailedFolders.Values.FirstOrDefault();
                }
                catch (OperationCanceledException)
                {
                    // The user cancelled the search.
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            },
            new GlobalProgressOptions("Procurando arquivos...", cancelable: true) { IsIndeterminate = true });
        return progress.Canceled ? (null, null) : (search, failure ?? progress.Error);
    }

    private void LogFailure(ArchiveImportMode mode, string stage, string fileName, Exception exception, string folder) =>
        logger.Error($"VN archive {mode} failed. Stage='{stage}', File='{fileName}', Exception='{exception.GetType().FullName}', Message='{HideFolder(exception.Message, folder)}'.");

    internal static string HideFolder(string message, string folder) => Regex.Replace(
        message,
        Regex.Escape(folder.TrimEnd('\\', '/')),
        "<path>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
