using System;
using System.IO;
using System.Text.RegularExpressions;
using Playnite.SDK;
using VnManager.PlayniteInstallation.Importing;

namespace VnManager.PlaynitePlugin.Importing;

/// <summary>Runs an import or a path update from the options window to the final summary.</summary>
internal sealed class ArchiveImportCommand(
    IPlayniteAPI api,
    ILogger logger,
    Func<ArchiveImportOptions> loadOptions,
    Action<ArchiveImportOptions> saveOptions)
{
    public void Run(ArchiveImportMode mode)
    {
        var options = new ArchiveImportDialog(api).Show(mode, loadOptions());
        if (options is null) return;

        saveOptions(options);
        var title = ArchiveImportDialog.GetTitle(mode);
        var (discovery, failure) = Discover(options);
        if (failure is not null)
        {
            LogFailure(mode, "discovery", "none", failure, options.Folder);
            api.Dialogs.ShowMessage("Não foi possível ler a pasta. Consulte extensions.log.", title);
            return;
        }

        if (discovery is null) return;
        if (discovery.Candidates.Count == 0)
        {
            api.Dialogs.ShowMessage("Nenhum arquivo encontrado com as opções escolhidas.", title);
            return;
        }

        var service = new ArchiveImportService(
            new PlayniteArchiveGameLibrary(api),
            (candidate, exception) => LogFailure(mode, "candidate", Path.GetFileName(candidate.InstallPath), exception, options.Folder));
        string summary;
        using (api.Database.BufferedUpdate())
        {
            summary = mode == ArchiveImportMode.Import
                ? service.Import(discovery).ToMessage()
                : service.UpdatePaths(discovery).ToMessage();
        }

        api.Dialogs.ShowMessage(summary, title);
    }

    // The library is only changed after the search, so cancelling leaves it untouched.
    private (ArchiveDiscoveryResult Discovery, Exception Failure) Discover(ArchiveImportOptions options)
    {
        ArchiveDiscoveryResult discovery = null;
        Exception failure = null;
        var progress = api.Dialogs.ActivateGlobalProgress(
            args =>
            {
                try
                {
                    discovery = ArchiveDiscovery.Find(options, args.CancelToken);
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
        return progress.Canceled ? (null, null) : (discovery, failure ?? progress.Error);
    }

    private void LogFailure(ArchiveImportMode mode, string stage, string fileName, Exception exception, string folder) =>
        logger.Error($"VN archive {mode} failed. Stage='{stage}', File='{fileName}', Exception='{exception.GetType().FullName}', Message='{HideFolder(exception.Message, folder)}'.");

    internal static string HideFolder(string message, string folder) => Regex.Replace(
        message,
        Regex.Escape(folder.TrimEnd('\\', '/')),
        "<path>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
