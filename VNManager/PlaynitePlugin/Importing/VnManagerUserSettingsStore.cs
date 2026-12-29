using System;
using System.IO;

namespace VnManager.PlaynitePlugin.Importing;

/// <summary>Playnite's plugin settings, telling a missing file from a corrupted one.</summary>
internal sealed class VnManagerUserSettingsStore(string path, Func<VnManagerUserSettings> load, Action<VnManagerUserSettings> save)
{
    public const string FileName = "config.json";
    public const string RecreatedMessage = "o arquivo de configuração config.json estava corrompido e foi recriado com os valores padrão. O antigo foi guardado em config.json.bak.";

    /// <summary>A corrupted file is copied to <c>.bak</c> and replaced by the default values.</summary>
    public VnManagerUserSettings Load(out bool wasRecreated)
    {
        wasRecreated = false;
        try
        {
            // Playnite returns null for a missing file and also for an empty one.
            if (load() is { } settings) return settings;
            if (!File.Exists(path)) return new VnManagerUserSettings();
        }
        catch (Exception exception) when (exception is not (IOException or UnauthorizedAccessException))
        {
            // The content is corrupted.
        }

        File.Copy(path, path + ".bak", overwrite: true);
        var defaults = new VnManagerUserSettings();
        save(defaults);
        wasRecreated = true;
        return defaults;
    }

    public void Save(VnManagerUserSettings settings) => save(settings);
}
