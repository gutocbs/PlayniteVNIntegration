namespace VnManager.PlayniteInstallation.Importing;

/// <summary>Identified archives, apart from the folders and archives that could not be read.</summary>
public sealed record ArchiveSearchResult(
    ArchiveDiscoveryResult Discovery,
    IReadOnlyDictionary<string, Exception> FailedFolders,
    IReadOnlyList<KeyValuePair<ArchiveCandidate, Exception>> UnreadableArchives);

/// <summary>Searches several folders; a failure affects only its own folder or archive.</summary>
public static class ArchiveSearch
{
    /// <summary>Searches <paramref name="folders"/> with the types and subfolder choice of <paramref name="options"/>.</summary>
    public static ArchiveSearchResult Run(IReadOnlyList<string> folders, ArchiveImportOptions options, CancellationToken cancellationToken)
    {
        if (folders is null) throw new ArgumentNullException(nameof(folders));
        if (options is null) throw new ArgumentNullException(nameof(options));

        var fileCount = 0;
        var candidates = new List<ArchiveCandidate>();
        var unreadable = new List<KeyValuePair<ArchiveCandidate, Exception>>();
        var failedFolders = new Dictionary<string, Exception>(StringComparer.OrdinalIgnoreCase);
        var searched = new List<string>();
        var foundPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // A parent comes before its subfolders, whose archives are then usually found already.
        foreach (var folder in folders.OrderBy(folder => folder.Length))
        {
            try
            {
                var root = WithSeparator(Path.GetFullPath(folder));
                var discovery = ArchiveDiscovery.Find(options with { Folder = root }, cancellationToken);
                var newCandidates = discovery.Candidates.Where(candidate => foundPaths.Add(candidate.InstallPath)).ToArray();
                fileCount += searched.Any(parent => Contains(parent, root, options.IncludeSubfolders)) ? newCandidates.Length : discovery.FileCount;
                searched.Add(root);
                foreach (var candidate in newCandidates)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        candidates.Add(candidate with { Fingerprint = ArchiveFingerprint.Compute(candidate.InstallPath) });
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        unreadable.Add(new KeyValuePair<ArchiveCandidate, Exception>(candidate, exception));
                    }
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failedFolders[folder] = exception;
            }
        }

        return new ArchiveSearchResult(new ArchiveDiscoveryResult(fileCount, candidates), failedFolders, unreadable);
    }

    private static string WithSeparator(string path) => path.TrimEnd('\\', '/') + "\\";

    private static bool Contains(string parent, string folder, bool includeSubfolders) => includeSubfolders
        ? folder.StartsWith(parent, StringComparison.OrdinalIgnoreCase)
        : string.Equals(folder, parent, StringComparison.OrdinalIgnoreCase);
}
