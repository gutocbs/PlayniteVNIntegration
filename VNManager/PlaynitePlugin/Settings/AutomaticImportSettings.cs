using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using VnManager.PlaynitePlugin.Importing;

namespace VnManager.PlaynitePlugin.Settings;

/// <summary>Options of the import that runs when Playnite opens, as edited in the settings page.</summary>
public sealed class AutomaticImportSettings : INotifyPropertyChanged
{
    private VnManagerUserSettings _saved = new();

    /// <summary>Raised with an empty name when every option is loaded.</summary>
    public event PropertyChangedEventHandler PropertyChanged;

    public bool IsEnabled { get; set; }
    public bool IncludeZip { get; set; }
    public bool IncludeRar { get; set; }
    public bool IncludeSevenZip { get; set; }
    public bool IncludeSubfolders { get; set; }
    public ObservableCollection<string> Folders { get; } = [];

    internal bool HasChanged =>
        (IsEnabled, IncludeZip, IncludeRar, IncludeSevenZip, IncludeSubfolders)
            != (_saved.AutomaticImport, _saved.AutomaticImportZip, _saved.AutomaticImportRar, _saved.AutomaticImportSevenZip, _saved.AutomaticImportSubfolders)
        || !Folders.SequenceEqual(_saved.AutomaticImportFolders);

    internal void Load(VnManagerUserSettings settings)
    {
        // A copy, because the caller may change its own object later.
        _saved = new VnManagerUserSettings
        {
            AutomaticImport = settings.AutomaticImport,
            AutomaticImportZip = settings.AutomaticImportZip,
            AutomaticImportRar = settings.AutomaticImportRar,
            AutomaticImportSevenZip = settings.AutomaticImportSevenZip,
            AutomaticImportSubfolders = settings.AutomaticImportSubfolders,
            AutomaticImportFolders = [.. settings.AutomaticImportFolders ?? []]
        };
        Reset();
    }

    internal void Reset()
    {
        IsEnabled = _saved.AutomaticImport;
        IncludeZip = _saved.AutomaticImportZip;
        IncludeRar = _saved.AutomaticImportRar;
        IncludeSevenZip = _saved.AutomaticImportSevenZip;
        IncludeSubfolders = _saved.AutomaticImportSubfolders;
        Folders.Clear();
        foreach (var folder in _saved.AutomaticImportFolders) Folders.Add(folder);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    internal void AddFolder(string folder)
    {
        if (!Folders.Any(existing => IsSameFolder(existing, folder))) Folders.Add(folder);
    }

    internal IEnumerable<string> Validate(Func<string, bool> directoryExists)
    {
        if (!IsEnabled) yield break;
        if (Folders.Count == 0) yield return "Importação > Pastas: adicione ao menos uma pasta.";

        // A saved folder may be in a drive that is not connected now.
        foreach (var folder in Folders.Except(_saved.AutomaticImportFolders).Where(folder => !directoryExists(folder)))
        {
            yield return $"Importação > Pastas: a pasta {folder} não existe.";
        }

        if (!IncludeZip && !IncludeRar && !IncludeSevenZip) yield return "Importação > Tipos de arquivo: marque ao menos um tipo.";
    }

    internal void ApplyTo(VnManagerUserSettings settings)
    {
        settings.AutomaticImport = IsEnabled;
        settings.AutomaticImportZip = IncludeZip;
        settings.AutomaticImportRar = IncludeRar;
        settings.AutomaticImportSevenZip = IncludeSevenZip;
        settings.AutomaticImportSubfolders = IncludeSubfolders;
        settings.AutomaticImportFolders = [.. Folders];
    }

    private static bool IsSameFolder(string first, string second) =>
        string.Equals(first.TrimEnd('\\', '/'), second.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
}
