using System;
using System.IO;

namespace VnManager.PlaynitePlugin.Importing;

/// <summary>Playnite's plugin settings, telling a missing file from a corrupted one.</summary>
internal sealed class VnManagerUserSettingsStore(string path, Func<VnManagerUserSettings> load, Action<VnManagerUserSettings> save)
{
    public const string FileName = "config.json";

    /// <exception cref="InvalidDataException">The file is corrupted.</exception>
    public VnManagerUserSettings Load()
    {
        VnManagerUserSettings settings;
        try
        {
            settings = load();
        }
        catch (Exception exception) when (exception is not (IOException or UnauthorizedAccessException))
        {
            throw new InvalidDataException("The plugin settings are corrupted.", exception);
        }

        // Playnite returns null for a missing file and also for an empty one.
        if (settings is null && File.Exists(path)) throw new InvalidDataException("The plugin settings are empty.");
        return settings ?? new VnManagerUserSettings();
    }

    public void Save(VnManagerUserSettings settings) => save(settings);

    public void BackUp() => File.Copy(path, path + ".bak", overwrite: true);
}
