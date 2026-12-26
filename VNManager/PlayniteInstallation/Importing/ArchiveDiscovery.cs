using System.Globalization;
using System.Text.RegularExpressions;

namespace VnManager.PlayniteInstallation.Importing;

public sealed record ArchiveCandidate(string GameName, string InstallPath);

/// <summary>Archives found in a folder; <c>FileCount</c> includes every part of a multipart archive.</summary>
public sealed record ArchiveDiscoveryResult(int FileCount, IReadOnlyList<ArchiveCandidate> Candidates);

/// <summary>Finds archives and reduces each multipart set to the file that starts its extraction.</summary>
public static class ArchiveDiscovery
{
    private const string RarFormat = "RAR";
    private const string ClassicZipFormat = "ZIP";
    private const string SevenZipFormat = "7Z";

    // The first matching pattern wins. Part numbers must be greater than zero, except in RAR sets.
    private static readonly (string Format, Regex Pattern)[] MultipartPatterns =
    [
        (RarFormat, CreatePattern(@"^(?<prefix>.+)\.part(?<number>[0-9]+)\.rar$")),
        (ClassicZipFormat, CreatePattern(@"^(?<prefix>.+)\.z(?<number>(?=[0-9]{2,}$)0*[1-9][0-9]*)$")),
        ("ZIP-NUMBERED", CreatePattern(@"^(?<prefix>.+)\.zip\.(?<number>(?=[0-9]{3,}$)0*[1-9][0-9]*)$")),
        (SevenZipFormat, CreatePattern(@"^(?<prefix>.+)\.7z\.(?<number>(?=[0-9]{3,}$)0*[1-9][0-9]*)$"))
    ];

    public static ArchiveDiscoveryResult Find(ArchiveImportOptions options, CancellationToken cancellationToken)
    {
        if (options is null) throw new ArgumentNullException(nameof(options));

        var archives = EnumerateFiles(new DirectoryInfo(options.Folder), options.IncludeSubfolders, cancellationToken)
            .Select(Classify)
            .Where(archive => archive is not null && IsIncluded(archive.Format, options))
            .Select(archive => archive!)
            .ToArray();

        // A classic ZIP set is Game.z01, Game.z02 and Game.zip: the .zip belongs to the set and starts it.
        var candidates = archives
            .GroupBy(archive => archive.GroupKey, StringComparer.OrdinalIgnoreCase)
            .Select(group => group
                .OrderBy(archive => archive.PartNumber)
                .ThenBy(archive => archive.Path, StringComparer.OrdinalIgnoreCase)
                .First())
            .Select(archive => new ArchiveCandidate(archive.GameName, archive.Path))
            .OrderBy(candidate => candidate.InstallPath, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return new ArchiveDiscoveryResult(archives.Length, candidates);
    }

    private static IEnumerable<FileInfo> EnumerateFiles(DirectoryInfo root, bool includeSubfolders, CancellationToken cancellationToken)
    {
        var pending = new Stack<DirectoryInfo>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            foreach (var entry in pending.Pop().EnumerateFileSystemInfos())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if ((entry.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;

                if (entry is FileInfo file)
                {
                    yield return file;
                }
                else if (includeSubfolders
                         && entry is DirectoryInfo directory
                         && (entry.Attributes & FileAttributes.ReparsePoint) == 0)
                {
                    pending.Push(directory);
                }
            }
        }
    }

    private static Archive? Classify(FileInfo file)
    {
        foreach (var (format, pattern) in MultipartPatterns)
        {
            var match = pattern.Match(file.Name);
            if (!match.Success) continue;

            if (long.TryParse(match.Groups["number"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                return CreateArchive(file, format, match.Groups["prefix"].Value, number);
            }

            if (format != RarFormat) return null;
            break;
        }

        var name = Path.GetFileNameWithoutExtension(file.Name);
        return file.Extension.ToUpperInvariant() switch
        {
            ".ZIP" => CreateArchive(file, ClassicZipFormat, name, partNumber: 0),
            ".RAR" => new Archive(file.FullName, RarFormat, name, 0, file.FullName),
            ".7Z" => new Archive(file.FullName, SevenZipFormat, name, 0, file.FullName),
            _ => null
        };
    }

    private static Archive CreateArchive(FileInfo file, string format, string gameName, long partNumber) =>
        new(file.FullName, format, gameName, partNumber, string.Join("|", file.DirectoryName, format, gameName));

    private static bool IsIncluded(string format, ArchiveImportOptions options) => format switch
    {
        RarFormat => options.IncludeRar,
        SevenZipFormat => options.IncludeSevenZip,
        _ => options.IncludeZip
    };

    private static Regex CreatePattern(string pattern) => new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private sealed record Archive(string Path, string Format, string GameName, long PartNumber, string GroupKey);
}
