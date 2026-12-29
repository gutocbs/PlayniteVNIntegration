using System.Text.Json;
using VnManager.PlayniteInstallation.Configuration;

namespace VnManager.PlayniteInstallation.Importing;

/// <summary>Remembers which game each imported archive became, by the archive's fingerprint.</summary>
public sealed class ImportedArchiveStore(string path)
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

    /// <exception cref="InvalidDataException">The file does not have a valid list.</exception>
    public Dictionary<string, Guid> Load()
    {
        if (!File.Exists(path)) return [];

        var content = File.ReadAllText(path);
        try
        {
            var entries = JsonSerializer.Deserialize<Document>(content)?.Archives ?? throw new InvalidDataException("The imported archive list is missing.");
            var archives = new Dictionary<string, Guid>();
            foreach (var entry in entries)
            {
                if (string.IsNullOrWhiteSpace(entry?.Fingerprint) || entry!.GameId == Guid.Empty)
                {
                    throw new InvalidDataException("The imported archive list has an incomplete entry.");
                }

                archives[entry.Fingerprint!] = entry.GameId;
            }

            return archives;
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The imported archive list is not valid JSON.", exception);
        }
    }

    public void Save(IReadOnlyDictionary<string, Guid> archives)
    {
        if (archives is null) throw new ArgumentNullException(nameof(archives));
        var entries = archives.Select(archive => new Entry(archive.Key, archive.Value)).ToArray();
        AtomicFile.Write(path, JsonSerializer.Serialize(new Document(entries), SerializerOptions));
    }

    public void BackUp() => File.Copy(path, path + ".bak", overwrite: true);

    private sealed record Document(IReadOnlyList<Entry?>? Archives);

    private sealed record Entry(string? Fingerprint, Guid GameId);
}
