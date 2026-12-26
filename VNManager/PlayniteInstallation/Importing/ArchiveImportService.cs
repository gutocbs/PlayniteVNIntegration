namespace VnManager.PlayniteInstallation.Importing;

public sealed record LibraryGame(Guid Id, bool IsInstalled);

public interface IArchiveGameLibrary
{
    /// <summary>Finds games by their whole name, ignoring case.</summary>
    IReadOnlyList<LibraryGame> FindByName(string name);

    void AddUninstalled(string name, string archivePath);

    void UpdateInstallDirectory(Guid gameId, string archivePath);
}

/// <summary>Applies discovered archives to the game library; a failure affects only its own archive.</summary>
public sealed class ArchiveImportService(IArchiveGameLibrary library, Action<ArchiveCandidate, Exception> reportFailure)
{
    public ImportSummary Import(ArchiveDiscoveryResult discovery)
    {
        if (discovery is null) throw new ArgumentNullException(nameof(discovery));

        var imported = 0;
        var skipped = 0;
        var failed = ForEachCandidate(discovery, candidate =>
        {
            // Looked up every time: an earlier candidate may have just added the same name.
            if (library.FindByName(candidate.GameName).Count > 0)
            {
                skipped++;
                return;
            }

            library.AddUninstalled(candidate.GameName, candidate.InstallPath);
            imported++;
        });
        return new ImportSummary(discovery.FileCount, imported, skipped, failed);
    }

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
