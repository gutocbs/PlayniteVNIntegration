using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using Playnite.SDK;
using VnManager.PlayniteInstallation.Configuration;

namespace VnManager.PlaynitePlugin.Settings;

/// <summary>State of the settings page. Playnite calls BeginEdit when the page opens and EndEdit when it is saved.</summary>
public sealed class VnManagerSettings : ISettings, INotifyPropertyChanged
{
    private readonly PluginConfigurationStore _store;
    private readonly Func<bool> _isInstallerRunning;
    private readonly ISettingsPrompts _prompts;
    private readonly ILogger _logger;
    private ConfigurationSnapshot _original = new(new PluginConfigurationValues(), [], []);

    internal VnManagerSettings(PluginConfigurationStore store, Func<bool> isInstallerRunning, ISettingsPrompts prompts, ILogger logger)
    {
        _store = store;
        _isInstallerRunning = isInstallerRunning;
        _prompts = prompts;
        _logger = logger;
    }

    public event PropertyChangedEventHandler PropertyChanged;

    public PluginConfigurationValues Values { get; private set; } = new();

    /// <summary>Locale Emulator profiles; empty when they cannot be read, and then the identifier is typed.</summary>
    public IReadOnlyList<LocaleEmulatorProfile> Profiles { get; private set; } = [];

    public bool HasProfiles => Profiles.Count > 0;

    /// <summary>Names the files that could not be read, or null.</summary>
    public string LoadWarning { get; private set; }

    public void BeginEdit()
    {
        _original = _store.Load();
        LoadWarning = _original.InvalidFiles.Count == 0
            ? null
            : $"Não foi possível ler {string.Join(", ", _original.InvalidFiles)}. Os campos mostram os valores padrão.";
        Notify(nameof(LoadWarning));
        StartEditing();
    }

    public void CancelEdit() => StartEditing();

    public bool VerifySettings(out List<string> errors)
    {
        errors = PluginConfigurationValidator.Validate(_original, Values, File.Exists, _isInstallerRunning).ToList();
        return errors.Count == 0;
    }

    public void EndEdit()
    {
        var result = _store.Save(_original, Values, _prompts.ConfirmReplacingInvalidFile);
        if (result.Failures.Count == 0) return;

        foreach (var failure in result.Failures)
        {
            _logger.Error($"Saving configuration failed. File='{failure.Key}', Exception='{failure.Value.GetType().FullName}'.");
        }

        _prompts.ShowSaveFailure(result.Failures.Keys.ToArray());
    }

    internal string BrowseFolder(string current) => SelectedOrCurrent(_prompts.SelectFolder(current), current);

    internal string BrowseExecutable(string current) => SelectedOrCurrent(_prompts.SelectExecutable(current), current);

    private static string SelectedOrCurrent(string selected, string current) => string.IsNullOrWhiteSpace(selected) ? current : selected;

    private void StartEditing()
    {
        Values.PropertyChanged -= ValuesChanged;
        Values = _original.Values.Clone();
        var profileId = Values.LocaleEmulatorProfileId;
        Notify(nameof(Values));
        LoadProfiles(profileId);
        Values.PropertyChanged += ValuesChanged;
    }

    private void ValuesChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PluginConfigurationValues.LocaleEmulatorExecutable)) return;

        // The path changes on every key; the disk is only read when the path can be complete.
        var executable = Values.LocaleEmulatorExecutable.Trim();
        if (executable.Length == 0 || executable.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            LoadProfiles(Values.LocaleEmulatorProfileId);
        }
    }

    private void LoadProfiles(string selectedId)
    {
        var profiles = LocaleEmulatorProfiles.Read(Values.LocaleEmulatorExecutable.Trim());
        var isMissing = profiles.Count > 0 && selectedId.Length > 0 && profiles.All(profile => profile.Id != selectedId);
        Profiles = isMissing ? [.. profiles, new LocaleEmulatorProfile(selectedId, selectedId)] : profiles;
        Notify(nameof(Profiles));
        Notify(nameof(HasProfiles));

        // Replacing its items makes the combo box clear the selection, which would lose the saved profile.
        Values.LocaleEmulatorProfileId = selectedId;
    }

    private void Notify(string propertyName) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
