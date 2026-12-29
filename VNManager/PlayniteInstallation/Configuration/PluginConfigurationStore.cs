using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace VnManager.PlayniteInstallation.Configuration;

/// <summary>Values as read from disk; missing and invalid files contribute their defaults.</summary>
public sealed record ConfigurationSnapshot(
    PluginConfigurationValues Values,
    IReadOnlyCollection<string> MissingFiles,
    IReadOnlyCollection<string> InvalidFiles);

/// <summary>Outcome per file name; <c>Skipped</c> has the invalid files that the user chose to keep.</summary>
public sealed record ConfigurationSaveResult(
    IReadOnlyList<string> Saved,
    IReadOnlyList<string> Skipped,
    IReadOnlyDictionary<string, Exception> Failures);

/// <summary>Edits the JSON files read by the launcher supervisor and by the installer, which run outside Playnite.</summary>
public sealed class PluginConfigurationStore(string settingsPath, string configurationDirectory)
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly string[] FileNames = ConfigurationField.All.Select(field => field.File).Distinct().ToArray();

    public ConfigurationSnapshot Load()
    {
        var values = new PluginConfigurationValues();
        var missing = new List<string>();
        var invalid = new List<string>();
        foreach (var file in FileNames)
        {
            try
            {
                if (ReadFile(file) is { } json)
                {
                    // Checked apart first, so that a file with a bad value does not leave some of its values behind.
                    ReadFields(file, json, new PluginConfigurationValues());
                    ReadFields(file, json, values);
                }
                else
                {
                    missing.Add(file);
                }
            }
            catch (Exception exception) when (IsUnreadable(exception))
            {
                invalid.Add(file);
            }
        }

        return new ConfigurationSnapshot(values, missing, invalid);
    }

    /// <summary>Writes only the values that differ from <paramref name="original"/>, each file on its own.</summary>
    public ConfigurationSaveResult Save(
        ConfigurationSnapshot original,
        PluginConfigurationValues edited,
        Func<string, bool> confirmReplacingInvalidFile)
    {
        if (original is null) throw new ArgumentNullException(nameof(original));
        if (edited is null) throw new ArgumentNullException(nameof(edited));
        if (confirmReplacingInvalidFile is null) throw new ArgumentNullException(nameof(confirmReplacingInvalidFile));

        var saved = new List<string>();
        var skipped = new List<string>();
        var failures = new Dictionary<string, Exception>();
        foreach (var changedFile in ConfigurationField.All
                     .Where(field => field.HasChanged(original.Values, edited))
                     .GroupBy(field => field.File))
        {
            try
            {
                var wasSaved = SaveFile(changedFile.Key, changedFile, edited, confirmReplacingInvalidFile);
                (wasSaved ? saved : skipped).Add(changedFile.Key);
            }
            catch (Exception exception)
            {
                failures.Add(changedFile.Key, exception);
            }
        }

        return new ConfigurationSaveResult(saved, skipped, failures);
    }

    private bool SaveFile(
        string file,
        IEnumerable<ConfigurationField> changedFields,
        PluginConfigurationValues edited,
        Func<string, bool> confirmReplacingInvalidFile)
    {
        var path = PathOf(file);
        JsonObject? json;
        try
        {
            json = ReadFile(file);
            if (json is not null) ReadFields(file, json, new PluginConfigurationValues());
        }
        catch (Exception exception) when (IsInvalidContent(exception))
        {
            if (!confirmReplacingInvalidFile(file)) return false;
            File.Copy(path, path + ".bak", overwrite: true);
            json = null;
        }

        if (json is null)
        {
            json = [];
            changedFields = changedFields.Union(RequiredFieldsOf(file)).ToArray();
        }
        else if (file != ConfigurationFiles.Settings)
        {
            // The screen shows a default for an absent value, but these files' readers need the value itself.
            changedFields = changedFields.Union(RequiredFieldsOf(file).Where(field => json.Find(field.Property) is null)).ToArray();
        }

        foreach (var field in changedFields)
        {
            json.Replace(field.Property, field.Write(edited, json.Find(field.Property, MatchCase(file))), MatchCase(file));
        }

        AddRequiredIntervals(file, json);
        WriteAtomically(path, json.ToJsonString(SerializerOptions));
        return true;
    }

    private JsonObject? ReadFile(string file)
    {
        var path = PathOf(file);
        if (!File.Exists(path)) return null;
        return JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? throw new JsonException("The configuration must be a JSON object.");
    }

    private static void ReadFields(string file, JsonObject json, PluginConfigurationValues values)
    {
        foreach (var field in FieldsOf(file))
        {
            if (json.Find(field.Property, MatchCase(file)) is { } node) field.Read(values, node);
        }

        if (file == ConfigurationFiles.Settings) FillLegacyFolders(json, values);
    }

    // Same fallback as the installer's SettingsStore: older files only have LibraryRoot.
    private static void FillLegacyFolders(JsonObject json, PluginConfigurationValues values)
    {
        var libraryRoot = json.Find("LibraryRoot", matchCase: true)?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(libraryRoot)) return;
        if (string.IsNullOrWhiteSpace(values.StagingRoot)) values.StagingRoot = Path.Combine(libraryRoot!, ".vn-orchestrator-staging");
        if (string.IsNullOrWhiteSpace(values.PortableLibraryRoot)) values.PortableLibraryRoot = libraryRoot!;
    }

    // Their readers need these intervals, which are not edited on the screen.
    private static void AddRequiredIntervals(string file, JsonObject json)
    {
        var (property, interval) = file switch
        {
            ConfigurationFiles.DiskImage => ("ReadinessPollInterval", "00:00:00.250"),
            ConfigurationFiles.LocaleEmulator or ConfigurationFiles.NoRegionLoader => ("pollingInterval", "00:00:01"),
            _ => (null, null)
        };
        if (property is not null && json.Find(property) is null) json.Replace(property, JsonValue.Create(interval));
    }

    private static void WriteAtomically(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporaryPath, content);
            if (File.Exists(path))
            {
                File.Replace(temporaryPath, path, destinationBackupFileName: null);
            }
            else
            {
                File.Move(temporaryPath, path);
            }
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    private string PathOf(string file) => file == ConfigurationFiles.Settings ? settingsPath : Path.Combine(configurationDirectory, file);

    private static IEnumerable<ConfigurationField> FieldsOf(string file) => ConfigurationField.All.Where(field => field.File == file);

    private static IEnumerable<ConfigurationField> RequiredFieldsOf(string file) => FieldsOf(file).Where(field => !field.IsOptional);

    private static bool MatchCase(string file) => file == ConfigurationFiles.Settings;

    private static bool IsUnreadable(Exception exception) =>
        exception is IOException or UnauthorizedAccessException || IsInvalidContent(exception);

    // JsonNode reports duplicated names as ArgumentException and values of another type as InvalidOperationException.
    private static bool IsInvalidContent(Exception exception) =>
        exception is JsonException or InvalidOperationException or FormatException or OverflowException or ArgumentException;
}
