namespace VnManager.PlayniteInstallation.Importing;

/// <summary>A save failure does not undo the import; the next one links the games again by path or name.</summary>
public sealed record ArchiveImportRunResult(ImportSummary Summary, Exception? SaveFailure);

/// <summary>Imports archives and keeps the list of imported archives up to date.</summary>
public sealed class ArchiveImportRun(ArchiveImportService service, ImportedArchiveStore store)
{
    /// <summary>A manual import restores deleted games and replaces an invalid list, after copying it.</summary>
    /// <exception cref="InvalidDataException">The list is invalid and the import is automatic.</exception>
    public ArchiveImportRunResult Apply(ArchiveDiscoveryResult discovery, bool isManual)
    {
        var archives = Load(isManual);
        var original = new Dictionary<string, Guid>(archives);
        var summary = service.Import(discovery, archives, restoresDeletedGames: isManual);
        if (archives.Count == original.Count && !archives.Except(original).Any()) return new ArchiveImportRunResult(summary, null);

        try
        {
            store.Save(archives);
            return new ArchiveImportRunResult(summary, null);
        }
        catch (Exception exception)
        {
            return new ArchiveImportRunResult(summary, exception);
        }
    }

    private Dictionary<string, Guid> Load(bool isManual)
    {
        try
        {
            return store.Load();
        }
        catch (InvalidDataException) when (isManual)
        {
            store.BackUp();
            return [];
        }
    }
}
