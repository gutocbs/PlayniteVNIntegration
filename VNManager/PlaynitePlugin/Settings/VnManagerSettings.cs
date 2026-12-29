using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Playnite.SDK;
using VnManager.PlayniteInstallation.Configuration;
using VnManager.PlayniteInstallation.VirtualDrives;
using VnManager.PlaynitePlugin.Importing;

namespace VnManager.PlaynitePlugin.Settings;

/// <summary>State of the settings page. Playnite calls BeginEdit when the page opens and EndEdit when it is saved.</summary>
public sealed class VnManagerSettings : ISettings, INotifyPropertyChanged
{
    private const string MissingDriveExecutable = "Imagens de disco > VirtualCloneDrive: informe o executável.";

    private readonly PluginConfigurationStore _store;
    private readonly Func<bool> _isInstallerRunning;
    private readonly ISettingsPrompts _prompts;
    private readonly IVirtualDriveSystem _driveSystem;
    private readonly VnManagerUserSettingsStore _userSettings;
    private readonly LogFolder _launcherLogs;
    private readonly LogFolder _installerLogs;
    private readonly ILogger _logger;
    private Exception _userSettingsFailure;
    private ConfigurationSnapshot _original = new(new PluginConfigurationValues(), [], []);

    internal VnManagerSettings(
        PluginConfigurationStore store,
        Func<bool> isInstallerRunning,
        ISettingsPrompts prompts,
        IVirtualDriveSystem driveSystem,
        VnManagerUserSettingsStore userSettings,
        LogFolder launcherLogs,
        LogFolder installerLogs,
        ILogger logger)
    {
        _store = store;
        _isInstallerRunning = isInstallerRunning;
        _prompts = prompts;
        _driveSystem = driveSystem;
        _userSettings = userSettings;
        _launcherLogs = launcherLogs;
        _installerLogs = installerLogs;
        _logger = logger;
        Drives = new VirtualDriveSettings(driveSystem, logger);
    }

    public event PropertyChangedEventHandler PropertyChanged;

    public PluginConfigurationValues Values { get; private set; } = new();

    /// <summary>Locale Emulator profiles; empty when they cannot be read, and then the identifier is typed.</summary>
    public IReadOnlyList<LocaleEmulatorProfile> Profiles { get; private set; } = [];

    public bool HasProfiles => Profiles.Count > 0;

    public VirtualDriveSettings Drives { get; }

    public AutomaticImportSettings AutomaticImport { get; } = new();

    /// <summary>True when the VirtualCloneDrive settings program can solve the warning about the drives.</summary>
    public bool OffersDriveProgram => Drives.SuggestsProgram && DriveProgram is not null;

    /// <summary>Names the files that could not be read, or null.</summary>
    public string LoadWarning { get; private set; }

    public void BeginEdit()
    {
        _original = _store.Load();
        AutomaticImport.Load(LoadUserSettings());
        LoadWarning = CreateLoadWarning();
        Notify(nameof(LoadWarning));
        StartEditing();
    }

    private VnManagerUserSettings LoadUserSettings()
    {
        _userSettingsFailure = null;
        try
        {
            return _userSettings.Load();
        }
        catch (Exception exception)
        {
            _userSettingsFailure = exception;
            _logger.Error($"Loading configuration failed. File='{VnManagerUserSettingsStore.FileName}', Exception='{exception.GetType().FullName}'.");
            return new VnManagerUserSettings();
        }
    }

    private string CreateLoadWarning()
    {
        var isCorrupted = _userSettingsFailure is InvalidDataException;
        var unreadableFiles = _original.InvalidFiles.ToList();
        if (_userSettingsFailure is not null && !isCorrupted) unreadableFiles.Add(VnManagerUserSettingsStore.FileName);

        var warnings = new List<string>();
        if (unreadableFiles.Count > 0) warnings.Add($"Não foi possível ler {string.Join(", ", unreadableFiles)}. Os campos mostram os valores padrão.");
        if (isCorrupted) warnings.Add("O arquivo de configuração config.json está corrompido. A aba Importação mostra os valores padrão; salve para recriá-lo.");
        return warnings.Count == 0 ? null : string.Join("\n", warnings);
    }

    public void CancelEdit()
    {
        AutomaticImport.Reset();
        StartEditing();
    }

    public bool VerifySettings(out List<string> errors)
    {
        errors = PluginConfigurationValidator.Validate(_original, Values, File.Exists, _isInstallerRunning).ToList();
        errors.AddRange(AutomaticImport.Validate(Directory.Exists));
        if (Drives.HasChanged)
        {
            if (string.IsNullOrWhiteSpace(Values.VirtualCloneDriveExecutable) && !errors.Contains(MissingDriveExecutable)) errors.Add(MissingDriveExecutable);
            errors.AddRange(Drives.Validate(_isInstallerRunning()));
        }

        return errors.Count == 0;
    }

    public void EndEdit()
    {
        var driveChange = ChangeDrives();
        SaveFiles();
        if (driveChange is not null) ReportDriveChange(driveChange);
    }

    internal void OpenDriveProgram()
    {
        if (DriveProgram is { } program) _prompts.OpenProgram(program);
    }

    internal void OpenLauncherLogs() => OpenLogs(_launcherLogs);

    internal void OpenInstallerLogs() => OpenLogs(_installerLogs);

    private void OpenLogs(LogFolder logs)
    {
        if (Directory.Exists(logs.Directory))
        {
            _prompts.OpenFolder(logs.Directory, logs.FindLatest());
        }
        else
        {
            _prompts.ShowMissingLogs();
        }
    }

    // The settings program is installed beside the configured VCDMount.exe.
    private string DriveProgram
    {
        get
        {
            try
            {
                var program = Path.Combine(Path.GetDirectoryName(Values.VirtualCloneDriveExecutable.Trim()) ?? string.Empty, "VCDPrefs.exe");
                return Path.IsPathRooted(program) && File.Exists(program) ? program : null;
            }
            catch (Exception exception) when (exception is ArgumentException or PathTooLongException)
            {
                return null;
            }
        }
    }

    // Runs before the files are saved, because they receive the letters that Windows really gave.
    private VirtualDriveChangeResult ChangeDrives()
    {
        if (!Drives.HasChanged)
        {
            if (Drives.LettersToAdopt is { } letters) Values.VirtualDriveLetters = letters;
            if (Drives.HasChangedAutomaticDrives) Values.AutomaticVirtualDrives = Drives.AutomaticDrives;
            return null;
        }

        var desired = Drives.Desired;
        var previousCount = 0;
        VirtualDriveChangeResult result = null;
        var stopwatch = Stopwatch.StartNew();
        try
        {
            _prompts.RunWithProgress("Ajustando os discos virtuais...", () =>
            {
                previousCount = _driveSystem.GetDrives().Count;
                result = new VirtualDriveChanger(_driveSystem, Thread.Sleep).Apply(desired);
            });
        }
        catch (Exception exception)
        {
            result ??= new VirtualDriveChangeResult(null, true, [], exception);
        }

        var details = $"PreviousCount={previousCount}, RequestedCount={desired.Count}, Letters='{(result.Letters is null ? "unknown" : string.Concat(result.Letters))}', DurationMs={stopwatch.ElapsedMilliseconds}";
        if (result.Failure is null)
        {
            _logger.Info($"Virtual drives changed. {details}.");
        }
        else
        {
            var outcome = result.Failure is OperationCanceledException ? "declined" : "failed";
            _logger.Error($"Changing virtual drives {outcome}. {details}, CountFailed={result.CountFailed}, Exception='{result.Failure.GetType().FullName}', Message='{result.Failure.Message}'.");
        }

        if (result.Letters is not null) Values.VirtualDriveLetters = result.Letters;
        if (!result.CountFailed && Drives.HasChangedAutomaticDrives) Values.AutomaticVirtualDrives = Drives.AutomaticDrives;
        Drives.Load(Values.VirtualDriveLetters, Values.AutomaticVirtualDrives);
        return result;
    }

    private void ReportDriveChange(VirtualDriveChangeResult result)
    {
        if (result.CountFailed)
        {
            const string Failure = "Não foi possível mudar a quantidade de discos.";
            if (DriveProgram is null)
            {
                _prompts.ShowDriveWarning(Failure);
            }
            else if (_prompts.ConfirmOpeningDriveProgram(Failure + " Abrir o VirtualCloneDrive para mudar por lá?"))
            {
                OpenDriveProgram();
            }
        }
        else if (result.Letters is null)
        {
            _prompts.ShowDriveWarning(VirtualDriveSettings.ReadWarning);
        }
        else if (result.UnchangedDrives.Count > 0)
        {
            var lines = result.UnchangedDrives.Select(drive => drive.Letter is null
                ? $"Disco {drive.Index + 1} está sem letra e não será usado. Atribua uma letra no Gerenciamento de Disco do Windows."
                : $"Disco {drive.Index + 1} continua em {drive.Letter}:.");
            _prompts.ShowDriveWarning("Algumas letras não mudaram:\n" + string.Join("\n", lines));
        }
    }

    private void SaveFiles()
    {
        var failures = _store.Save(_original, Values, _prompts.ConfirmReplacingInvalidFile).Failures.ToDictionary(failure => failure.Key, failure => failure.Value);
        try
        {
            SaveUserSettings();
        }
        catch (Exception exception)
        {
            failures.Add(VnManagerUserSettingsStore.FileName, exception);
        }

        if (failures.Count == 0) return;

        foreach (var failure in failures)
        {
            _logger.Error($"Saving configuration failed. File='{failure.Key}', Exception='{failure.Value.GetType().FullName}'.");
        }

        _prompts.ShowSaveFailure(failures.Keys.ToArray());
    }

    // Read again, because the import window writes its own options to the same place.
    private void SaveUserSettings()
    {
        var isCorrupted = _userSettingsFailure is InvalidDataException;
        if (!AutomaticImport.HasChanged && !isCorrupted) return;

        // The page shows default values, which must not replace the ones that could not be read.
        if (_userSettingsFailure is not null && !isCorrupted) throw _userSettingsFailure;

        VnManagerUserSettings settings;
        try
        {
            settings = _userSettings.Load();
        }
        catch (InvalidDataException)
        {
            if (!_prompts.ConfirmReplacingInvalidFile(VnManagerUserSettingsStore.FileName)) return;
            _userSettings.BackUp();
            settings = new VnManagerUserSettings();
        }

        AutomaticImport.ApplyTo(settings);
        _userSettings.Save(settings);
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
        Drives.Load(Values.VirtualDriveLetters, Values.AutomaticVirtualDrives);
        Notify(nameof(OffersDriveProgram));
        Values.PropertyChanged += ValuesChanged;
    }

    private void ValuesChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PluginConfigurationValues.VirtualCloneDriveExecutable)) Notify(nameof(OffersDriveProgram));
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
