using System.Globalization;

namespace Launcher.Logging;

public sealed record LogRetentionResult(int Deleted, int Failed);

public static class DailyLogFiles
{
    private const string DateFormat = "yyyy-MM-dd";

    public static string ResolvePath(string baseLogPath, DateOnly date)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseLogPath);

        var fullPath = Path.GetFullPath(baseLogPath);
        var directory = Path.GetDirectoryName(fullPath) ?? AppContext.BaseDirectory;
        var stem = Path.GetFileNameWithoutExtension(fullPath);
        var extension = Path.GetExtension(fullPath);
        return Path.Combine(
            directory,
            $"{stem}-{date.ToString(DateFormat, CultureInfo.InvariantCulture)}{extension}");
    }

    public static LogRetentionResult ApplyRetention(string activeLogPath, int maxLogFiles)
    {
        var deleted = 0;
        var failed = 0;

        try
        {
            var activeFullPath = Path.GetFullPath(activeLogPath);
            var directory = Path.GetDirectoryName(activeFullPath);
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
            {
                return new LogRetentionResult(deleted, failed);
            }

            var activeStem = Path.GetFileNameWithoutExtension(activeFullPath);
            var stem = TryGetActiveBaseStem(activeStem, out var baseStem)
                ? baseStem
                : activeStem;
            var extension = Path.GetExtension(activeFullPath);
            var prefix = stem + "-";
            var candidates = new List<(string Path, DateOnly Date)>();

            foreach (var path in Directory.EnumerateFiles(directory))
            {
                try
                {
                    if (Path.GetFullPath(path).Equals(activeFullPath, StringComparison.OrdinalIgnoreCase) ||
                        (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0 ||
                        !TryGetDate(Path.GetFileName(path), prefix, extension, out var date))
                    {
                        continue;
                    }

                    candidates.Add((path, date));
                }
                catch
                {
                    // Ignore entries which cannot be inspected.
                }
            }

            var keepOtherFiles = Math.Max(0, maxLogFiles - 1);
            foreach (var candidate in candidates
                .OrderByDescending(candidate => candidate.Date)
                .Skip(keepOtherFiles))
            {
                try
                {
                    File.Delete(candidate.Path);
                    deleted++;
                }
                catch
                {
                    failed++;
                }
            }
        }
        catch
        {
            // Retention is auxiliary infrastructure and must not prevent launching.
        }

        return new LogRetentionResult(deleted, failed);
    }

    private static bool TryGetDate(string fileName, string prefix, string extension, out DateOnly date)
    {
        date = default;
        if (!fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
            !fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var dateLength = fileName.Length - prefix.Length - extension.Length;
        return dateLength == DateFormat.Length &&
            DateOnly.TryParseExact(
                fileName.AsSpan(prefix.Length, dateLength),
                DateFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out date);
    }

    private static bool TryGetActiveBaseStem(string activeStem, out string baseStem)
    {
        baseStem = string.Empty;
        if (activeStem.Length <= DateFormat.Length + 1 ||
            activeStem[^ (DateFormat.Length + 1)] != '-' ||
            !DateOnly.TryParseExact(
                activeStem.AsSpan(activeStem.Length - DateFormat.Length),
                DateFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out _))
        {
            return false;
        }

        baseStem = activeStem[..^ (DateFormat.Length + 1)];
        return true;
    }
}
