using VnManager.PlayniteInstallation.Domain;

namespace VnManager.PlayniteInstallation.Importing;

public sealed record LibraryGame(Guid Id, bool IsInstalled, string? InstallDirectory);

public interface IArchiveGameLibrary
{
    /// <summary>Returns null when the game was deleted.</summary>
    LibraryGame? Find(Guid gameId);

    /// <summary>Finds an uninstalled game that points to the archive, ignoring case.</summary>
    LibraryGame? FindUninstalledByPath(string archivePath);

    /// <summary>Finds games by their whole name, ignoring case.</summary>
    IReadOnlyList<LibraryGame> FindByName(string name);

    Guid AddUninstalled(string name, string archivePath);

    void UpdateInstallDirectory(Guid gameId, string archivePath);
}

/// <summary>Applies discovered archives to the game library; a failure affects only its own archive.</summary>
public sealed class ArchiveImportService(
    IArchiveGameLibrary library,
    Action<ArchiveCandidate, Exception> reportFailure,
    Func<string, bool> mayExist)
{
    /// <param name="discovery">Archives with their fingerprints.</param>
    /// <param name="importedArchives">Game of each known fingerprint; receives the archives handled here.</param>
    /// <param name="restoresDeletedGames">Whether an archive whose game was deleted is imported again.</param>
    public ImportSummary Import(ArchiveDiscoveryResult discovery, IDictionary<string, Guid> importedArchives, bool restoresDeletedGames)
    {
        if (discovery is null) throw new ArgumentNullException(nameof(discovery));
        if (importedArchives is null) throw new ArgumentNullException(nameof(importedArchives));

        var imported = 0;
        var moved = 0;
        var skipped = 0;
        var failed = ForEachCandidate(discovery, candidate =>
        {
            var isKnown = importedArchives.TryGetValue(candidate.Fingerprint, out var gameId);
            var game = isKnown ? library.Find(gameId) : null;
            if (isKnown && game is null && !restoresDeletedGames)
            {
                skipped++;
                return;
            }

            // Looked up every time: an earlier candidate may have just added the same name.
            game ??= library.FindUninstalledByPath(candidate.InstallPath) ?? library.FindByName(candidate.GameName).FirstOrDefault();
            if (game is null)
            {
                importedArchives[candidate.Fingerprint] = library.AddUninstalled(candidate.GameName, candidate.InstallPath);
                imported++;
                return;
            }

            if (HasLostArchive(game))
            {
                library.UpdateInstallDirectory(game.Id, candidate.InstallPath);
                moved++;
            }
            else
            {
                skipped++;
            }

            importedArchives[candidate.Fingerprint] = game.Id;
        });
        return new ImportSummary(discovery.FileCount, imported, moved, skipped, failed);
    }

    /// <summary>An archive in a disconnected drive may still exist.</summary>
    public static bool MayExist(string path) => File.Exists(path) || !Directory.Exists(Path.GetPathRoot(path));

    // Copies and games from other stores keep their directory.
    private bool HasLostArchive(LibraryGame game) =>
        !game.IsInstalled && ForwardableArchivePath.IsSupported(game.InstallDirectory) && !mayExist(game.InstallDirectory!);

    public UpdateSummary UpdatePaths(ArchiveDiscoveryResult discovery)
    {
        if (discovery is null) throw new ArgumentNullException(nameof(discovery));

        var updated = 0;
        var notFound = new List<string>();
        var duplicates = new List<string>();
        var alreadyInstalled = new List<string>();
        var failed = ForEachCandidate(discovery, candidate =>
        {
            var games = library.FindByName(candidate.GameName);
            if (games.Count == 0)
            {
                notFound.Add(candidate.GameName);
            }
            else if (games.Count > 1)
            {
                duplicates.Add(candidate.GameName);
            }
            else if (games[0].IsInstalled)
            {
                alreadyInstalled.Add(candidate.GameName);
            }
            else
            {
                library.UpdateInstallDirectory(games[0].Id, candidate.InstallPath);
                updated++;
            }
        });
        return new UpdateSummary(discovery.FileCount, updated, notFound, duplicates, alreadyInstalled, failed);
    }

    private int ForEachCandidate(ArchiveDiscoveryResult discovery, Action<ArchiveCandidate> apply)
    {
        var failed = 0;
        foreach (var candidate in discovery.Candidates)
        {
            try
            {
                apply(candidate);
            }
            catch (Exception exception)
            {
                failed++;
                reportFailure(candidate, exception);
            }
        }

        return failed;
    }
}
