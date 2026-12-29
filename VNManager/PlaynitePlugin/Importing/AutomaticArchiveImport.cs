using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Playnite.SDK;
using VnManager.PlayniteInstallation.Importing;
using VnManager.PlayniteInstallation.Transport;

namespace VnManager.PlaynitePlugin.Importing;

/// <summary>Imports new archives when Playnite opens. The search runs in the background; the library changes on the window thread.</summary>
/// <remarks>The second argument of <paramref name="notify"/> tells whether the message is a problem.</remarks>
internal sealed class AutomaticArchiveImport(
    IUiDispatcher dispatcher,
    IArchiveGameLibrary library,
    ImportedArchiveStore importedArchives,
    Action<string, bool> notify,
    ILogger logger) : IDisposable
{
    private const string ImportFailure = "VN Manager: não foi possível concluir a importação automática. Consulte extensions.log.";

    private readonly CancellationTokenSource _cancellation = new();

    /// <summary>The task ends after the search, when the library change is already queued. It never fails.</summary>
    public Task Start(VnManagerUserSettingsStore userSettings)
    {
        VnManagerUserSettings settings;
        try
        {
            settings = userSettings.Load(out var wasRecreated);
            if (wasRecreated) ReportRecreatedSettings();
        }
        catch (Exception exception)
        {
            LogFailure("settings", VnManagerUserSettingsStore.FileName, exception);
            notify(ImportFailure, true);
            return Task.CompletedTask;
        }

        if (!settings.AutomaticImport) return Task.CompletedTask;

        var folders = settings.AutomaticImportFolders?.ToArray() ?? [];
        var options = settings.ToAutomaticImportOptions();
        var cancellationToken = _cancellation.Token;
        return Task.Run(() =>
        {
            var stopwatch = Stopwatch.StartNew();
            try
            {
                var search = ArchiveSearch.Run(folders, options, cancellationToken);
                dispatcher.BeginInvoke(() => Finish(search, stopwatch));
            }
            catch (OperationCanceledException)
            {
                // Playnite is closing.
            }
            catch (Exception exception)
            {
                LogFailure("search", "none", exception);
            }
        });
    }

    // Not disposed, because the search may still be reading its token.
    public void Dispose() => _cancellation.Cancel();

    private void Finish(ArchiveSearchResult search, Stopwatch stopwatch)
    {
        if (_cancellation.IsCancellationRequested) return;

        foreach (var archive in search.UnreadableArchives) LogFailure("fingerprint", Path.GetFileName(archive.Key.InstallPath), archive.Value);
        foreach (var folder in search.FailedFolders) LogFailure("folder", "none", folder.Value);
        try
        {
            Import(search, stopwatch);
        }
        catch (InvalidDataException exception)
        {
            LogFailure("imported-list", "imported-archives.json", exception);
            notify("VN Manager: a lista de arquivos importados está ilegível. Use Importar arquivos no menu para recriá-la.", true);
        }
        catch (Exception exception)
        {
            LogFailure("import", "none", exception);
            notify(ImportFailure, true);
        }
    }

    private void Import(ArchiveSearchResult search, Stopwatch stopwatch)
    {
        // BufferedUpdate is not used: it holds back the events of the whole library, which Playnite may be updating now.
        var service = new ArchiveImportService(
            library,
            (candidate, exception) => LogFailure("candidate", Path.GetFileName(candidate.InstallPath), exception),
            ArchiveImportService.MayExist);
        var result = new ArchiveImportRun(service, importedArchives).Apply(search.Discovery, isManual: false);
        var summary = result.Summary;
        logger.Info($"Automatic import finished. Found={summary.Found}, Imported={summary.Imported}, Moved={summary.Moved}, Skipped={summary.Skipped}, Failed={summary.Failed + search.UnreadableArchives.Count}, FailedFolders={search.FailedFolders.Count}, DurationMs={stopwatch.ElapsedMilliseconds}.");

        if (summary.Imported > 0) notify(summary.Imported == 1 ? "VN Manager: 1 jogo importado." : $"VN Manager: {summary.Imported} jogos importados.", false);

        var problems = search.FailedFolders.Keys.Select(folder => $"VN Manager: não foi possível ler a pasta {folder}.").ToList();
        if (result.SaveFailure is not null)
        {
            LogFailure("imported-list", "imported-archives.json", result.SaveFailure);
            problems.Add("VN Manager: não foi possível guardar a lista de arquivos importados. Consulte extensions.log.");
        }

        if (problems.Count > 0) notify(string.Join("\n", problems), true);
    }

    private void ReportRecreatedSettings()
    {
        logger.Warn($"Corrupted settings were replaced by the default values. File='{VnManagerUserSettingsStore.FileName}'.");
        notify($"VN Manager: {VnManagerUserSettingsStore.RecreatedMessage} A importação automática foi desligada; ative-a de novo nas configurações do plugin.", true);
    }

    // The exception message is left out because it can have the full path.
    private void LogFailure(string stage, string fileName, Exception exception) =>
        logger.Error($"Automatic import failed. Stage='{stage}', File='{fileName}', Exception='{exception.GetType().FullName}', HResult=0x{exception.HResult:X8}.");
}
