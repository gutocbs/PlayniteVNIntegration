using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace VnManager.PlayniteInstallation.Configuration;

/// <summary>
/// Configuration as edited by the user. Numbers stay as text so that validation can reject what was typed;
/// process and service lists have one item per line.
/// </summary>
public sealed class PluginConfigurationValues : ObservableValues
{
    private string _stagingRoot = string.Empty;
    private string _portableLibraryRoot = string.Empty;
    private string _installerLogDays = "14";
    private string _virtualCloneDriveExecutable = string.Empty;
    private string _mountTimeoutSeconds = "30";
    private string _autoPlayWindowSeconds = "3";
    private string _localeEmulatorExecutable = string.Empty;
    private string _localeEmulatorProfileId = string.Empty;
    private string _noRegionLoaderExecutable = string.Empty;
    private string _monitorProcesses = string.Empty;
    private string _gameStartTimeoutSeconds = "120";
    private string _monitorWindowSeconds = "5";
    private string _cleanupProcesses = string.Empty;
    private string _cleanupServices = string.Empty;
    private string _launcherLogDays = "14";

    public string StagingRoot { get => _stagingRoot; set => SetField(ref _stagingRoot, value); }
    public string PortableLibraryRoot { get => _portableLibraryRoot; set => SetField(ref _portableLibraryRoot, value); }
    public string InstallerLogDays { get => _installerLogDays; set => SetField(ref _installerLogDays, value); }
    public string VirtualCloneDriveExecutable { get => _virtualCloneDriveExecutable; set => SetField(ref _virtualCloneDriveExecutable, value); }
    public string MountTimeoutSeconds { get => _mountTimeoutSeconds; set => SetField(ref _mountTimeoutSeconds, value); }
    public string AutoPlayWindowSeconds { get => _autoPlayWindowSeconds; set => SetField(ref _autoPlayWindowSeconds, value); }
    public string LocaleEmulatorExecutable { get => _localeEmulatorExecutable; set => SetField(ref _localeEmulatorExecutable, value); }
    public string LocaleEmulatorProfileId { get => _localeEmulatorProfileId; set => SetField(ref _localeEmulatorProfileId, value); }
    public string NoRegionLoaderExecutable { get => _noRegionLoaderExecutable; set => SetField(ref _noRegionLoaderExecutable, value); }
    public string MonitorProcesses { get => _monitorProcesses; set => SetField(ref _monitorProcesses, value); }
    public string GameStartTimeoutSeconds { get => _gameStartTimeoutSeconds; set => SetField(ref _gameStartTimeoutSeconds, value); }
    public string MonitorWindowSeconds { get => _monitorWindowSeconds; set => SetField(ref _monitorWindowSeconds, value); }
    public string CleanupProcesses { get => _cleanupProcesses; set => SetField(ref _cleanupProcesses, value); }
    public string CleanupServices { get => _cleanupServices; set => SetField(ref _cleanupServices, value); }
    public string LauncherLogDays { get => _launcherLogDays; set => SetField(ref _launcherLogDays, value); }

    /// <summary>Letters of the virtual drives that the installer may use, in disc order; null when never configured.</summary>
    public IReadOnlyList<char>? VirtualDriveLetters { get; set; }

    /// <summary>Zero-based drives whose letter Windows chooses; only the settings page uses them. Null when never configured.</summary>
    public IReadOnlyList<int>? AutomaticVirtualDrives { get; set; }

    public ObservableCollection<ExecutableRuleValues> ExecutableRules { get; private set; } = [];

    public PluginConfigurationValues Clone()
    {
        var clone = (PluginConfigurationValues)MemberwiseClone();
        clone.ClearSubscribers();
        clone.ExecutableRules = new ObservableCollection<ExecutableRuleValues>(ExecutableRules.Select(rule => rule.Clone()));
        return clone;
    }
}

/// <summary>Additional limits and cleanup for one executable; its lists are separated by commas.</summary>
public sealed class ExecutableRuleValues : ObservableValues
{
    private string _name = string.Empty;
    private string _timeoutSeconds = string.Empty;
    private string _cleanupProcesses = string.Empty;
    private string _cleanupServices = string.Empty;

    public string Name { get => _name; set => SetField(ref _name, value); }
    public string TimeoutSeconds { get => _timeoutSeconds; set => SetField(ref _timeoutSeconds, value); }
    public string CleanupProcesses { get => _cleanupProcesses; set => SetField(ref _cleanupProcesses, value); }
    public string CleanupServices { get => _cleanupServices; set => SetField(ref _cleanupServices, value); }

    internal ExecutableRuleValues Clone() => new()
    {
        Name = Name,
        TimeoutSeconds = TimeoutSeconds,
        CleanupProcesses = CleanupProcesses,
        CleanupServices = CleanupServices
    };

    internal bool HasSameValues(ExecutableRuleValues other) =>
        Name == other.Name
        && TimeoutSeconds == other.TimeoutSeconds
        && CleanupProcesses == other.CleanupProcesses
        && CleanupServices == other.CleanupServices;
}

public abstract class ObservableValues : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    // Null comes from cleared input controls and means an empty text.
    protected void SetField(ref string field, string? value, [CallerMemberName] string? propertyName = null)
    {
        var text = value ?? string.Empty;
        if (string.Equals(field, text, StringComparison.Ordinal)) return;
        field = text;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    protected void ClearSubscribers() => PropertyChanged = null;
}
