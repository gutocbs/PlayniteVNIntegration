using System.Globalization;
using System.Text.Json.Nodes;

namespace VnManager.PlayniteInstallation.Configuration;

public static class ConfigurationFiles
{
    public const string Settings = "settings.json";
    public const string DiskImage = "disk-image.json";
    public const string LocaleEmulator = "locale-emulator.json";
    public const string NoRegionLoader = "no-region-loader.json";
    public const string ProcessManagement = "process-management.json";
    public const string Logging = "logging.json";
}

/// <summary>Connects one JSON property to one edited value.</summary>
internal sealed class ConfigurationField(
    string file,
    string property,
    Action<PluginConfigurationValues, JsonNode> read,
    Func<PluginConfigurationValues, JsonNode?, JsonNode> write,
    Func<PluginConfigurationValues, PluginConfigurationValues, bool> hasSameValue,
    bool isOptional = false)
{
    public string File { get; } = file;

    public string Property { get; } = property;

    /// <summary>An optional field is only written when the user changes it; its absence has a meaning of its own.</summary>
    public bool IsOptional { get; } = isOptional;

    /// <summary>Copies the JSON value; throws when it has another type.</summary>
    public void Read(PluginConfigurationValues values, JsonNode node) => read(values, node);

    /// <summary>Creates the new JSON value; receives the current one so that its unknown content can be kept.</summary>
    public JsonNode Write(PluginConfigurationValues values, JsonNode? current) => write(values, current);

    public bool HasChanged(PluginConfigurationValues original, PluginConfigurationValues edited) => !hasSameValue(original, edited);

    public static IReadOnlyList<ConfigurationField> All { get; } =
    [
        Text(ConfigurationFiles.Settings, "StagingRoot", values => values.StagingRoot, (values, text) => values.StagingRoot = text),
        Text(ConfigurationFiles.Settings, "PortableLibraryRoot", values => values.PortableLibraryRoot, (values, text) => values.PortableLibraryRoot = text),
        Number(ConfigurationFiles.Settings, "MaxLogFiles", values => values.InstallerLogDays, (values, text) => values.InstallerLogDays = text),
        Text(ConfigurationFiles.DiskImage, "VirtualCloneDriveExecutable", values => values.VirtualCloneDriveExecutable, (values, text) => values.VirtualCloneDriveExecutable = text),
        Seconds(ConfigurationFiles.DiskImage, "MountReadinessTimeout", values => values.MountTimeoutSeconds, (values, text) => values.MountTimeoutSeconds = text),
        Seconds(ConfigurationFiles.DiskImage, "AutoPlayObservationWindow", values => values.AutoPlayWindowSeconds, (values, text) => values.AutoPlayWindowSeconds = text),
        new(
            ConfigurationFiles.DiskImage,
            "VirtualDriveLetters",
            (values, node) => values.VirtualDriveLetters = node.AsArray().Select(ToDriveLetter).ToArray(),
            (values, _) => new JsonArray((values.VirtualDriveLetters ?? []).Select(letter => (JsonNode?)JsonValue.Create(letter.ToString())).ToArray()),
            (original, edited) => HasSameItems(original.VirtualDriveLetters, edited.VirtualDriveLetters),
            isOptional: true),
        new(
            ConfigurationFiles.DiskImage,
            "AutomaticVirtualDrives",
            (values, node) => values.AutomaticVirtualDrives = node.AsArray().Select(item => item!.GetValue<int>()).ToArray(),
            (values, _) => new JsonArray((values.AutomaticVirtualDrives ?? []).Select(index => (JsonNode?)JsonValue.Create(index)).ToArray()),
            (original, edited) => HasSameItems(original.AutomaticVirtualDrives, edited.AutomaticVirtualDrives),
            isOptional: true),
        Text(ConfigurationFiles.LocaleEmulator, "localeEmulatorExecutable", values => values.LocaleEmulatorExecutable, (values, text) => values.LocaleEmulatorExecutable = text),
        Text(ConfigurationFiles.LocaleEmulator, "profileId", values => values.LocaleEmulatorProfileId, (values, text) => values.LocaleEmulatorProfileId = text),
        Text(ConfigurationFiles.NoRegionLoader, "noRegionLoaderExecutable", values => values.NoRegionLoaderExecutable, (values, text) => values.NoRegionLoaderExecutable = text),
        Lines(ConfigurationFiles.ProcessManagement, "monitorProcesses", values => values.MonitorProcesses, (values, text) => values.MonitorProcesses = text),
        Number(ConfigurationFiles.ProcessManagement, "preferredProcessDetectionWindowSeconds", values => values.MonitorWindowSeconds, (values, text) => values.MonitorWindowSeconds = text),
        Number(ConfigurationFiles.ProcessManagement, "globalTimeout", values => values.GameStartTimeoutSeconds, (values, text) => values.GameStartTimeoutSeconds = text),
        Lines(ConfigurationFiles.ProcessManagement, "globalCleanupProcesses", values => values.CleanupProcesses, (values, text) => values.CleanupProcesses = text),
        Lines(ConfigurationFiles.ProcessManagement, "globalCleanupServices", values => values.CleanupServices, (values, text) => values.CleanupServices = text),
        new(ConfigurationFiles.ProcessManagement, "executables", ExecutableRulesJson.Read, ExecutableRulesJson.Write, ExecutableRulesJson.HasSameRules),
        Number(ConfigurationFiles.Logging, "MaxLogFiles", values => values.LauncherLogDays, (values, text) => values.LauncherLogDays = text)
    ];

    private static bool HasSameItems<T>(IReadOnlyList<T>? original, IReadOnlyList<T>? edited) =>
        original is null ? edited is null : edited is not null && original.SequenceEqual(edited);

    private static char ToDriveLetter(JsonNode? node)
    {
        var text = node?.GetValue<string>();
        var letter = text?.Length == 1 ? char.ToUpperInvariant(text[0]) : default;
        return letter is >= 'A' and <= 'Z' ? letter : throw new FormatException("A virtual drive needs one letter.");
    }

    internal static JsonNode ToNumber(string text) => JsonValue.Create(int.Parse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture))!;

    internal static string FromNumber(JsonNode node) => node.GetValue<int>().ToString(CultureInfo.InvariantCulture);

    internal static JsonArray ToArray(string text, params char[] separators) => new(text
        .Split(separators, StringSplitOptions.RemoveEmptyEntries)
        .Select(item => item.Trim())
        .Where(item => item.Length > 0)
        .Select(item => (JsonNode?)JsonValue.Create(item))
        .ToArray());

    internal static string FromArray(JsonNode node, string separator) =>
        string.Join(separator, node.AsArray().Where(item => item is not null).Select(item => item!.GetValue<string>()));

    private static ConfigurationField Text(string file, string property, Func<PluginConfigurationValues, string> get, Action<PluginConfigurationValues, string> set) =>
        Create(file, property, get, set, node => node.GetValue<string>(), text => JsonValue.Create(text.Trim())!);

    private static ConfigurationField Number(string file, string property, Func<PluginConfigurationValues, string> get, Action<PluginConfigurationValues, string> set) =>
        Create(file, property, get, set, FromNumber, ToNumber);

    private static ConfigurationField Lines(string file, string property, Func<PluginConfigurationValues, string> get, Action<PluginConfigurationValues, string> set) =>
        Create(file, property, get, set, node => FromArray(node, "\r\n"), text => ToArray(text, '\r', '\n'));

    // Times are edited in whole seconds; the stored fraction stays in the file unless the user changes the value.
    private static ConfigurationField Seconds(string file, string property, Func<PluginConfigurationValues, string> get, Action<PluginConfigurationValues, string> set) =>
        Create(
            file,
            property,
            get,
            set,
            node => Math.Ceiling(TimeSpan.Parse(node.GetValue<string>(), CultureInfo.InvariantCulture).TotalSeconds).ToString(CultureInfo.InvariantCulture),
            text => JsonValue.Create(TimeSpan.FromSeconds(int.Parse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture)).ToString("c", CultureInfo.InvariantCulture))!);

    private static ConfigurationField Create(
        string file,
        string property,
        Func<PluginConfigurationValues, string> get,
        Action<PluginConfigurationValues, string> set,
        Func<JsonNode, string> parse,
        Func<string, JsonNode> format) =>
        new(
            file,
            property,
            (values, node) => set(values, parse(node)),
            (values, _) => format(get(values)),
            (original, edited) => string.Equals(get(original), get(edited), StringComparison.Ordinal));
}
