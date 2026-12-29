using System.Collections.Generic;
using VnManager.PlayniteInstallation.Importing;

namespace VnManager.PlaynitePlugin.Importing;

/// <summary>Options that only the plugin reads, stored by Playnite. The defaults match the former import script.</summary>
public sealed class VnManagerUserSettings
{
    public string ImportFolder { get; set; } = string.Empty;
    public bool ImportZip { get; set; } = true;
    public bool ImportRar { get; set; } = true;
    public bool ImportSevenZip { get; set; } = true;
    public bool ImportSubfolders { get; set; } = true;

    public bool AutomaticImport { get; set; }
    public List<string> AutomaticImportFolders { get; set; } = [];
    public bool AutomaticImportZip { get; set; } = true;
    public bool AutomaticImportRar { get; set; } = true;
    public bool AutomaticImportSevenZip { get; set; } = true;
    public bool AutomaticImportSubfolders { get; set; } = true;

    internal ArchiveImportOptions ToImportOptions() =>
        new(ImportFolder ?? string.Empty, ImportZip, ImportRar, ImportSevenZip, ImportSubfolders);

    /// <summary>The searched folders are <see cref="AutomaticImportFolders"/>, so the options have no folder.</summary>
    internal ArchiveImportOptions ToAutomaticImportOptions() =>
        new(string.Empty, AutomaticImportZip, AutomaticImportRar, AutomaticImportSevenZip, AutomaticImportSubfolders);

    internal void SetImportOptions(ArchiveImportOptions options)
    {
        ImportFolder = options.Folder;
        ImportZip = options.IncludeZip;
        ImportRar = options.IncludeRar;
        ImportSevenZip = options.IncludeSevenZip;
        ImportSubfolders = options.IncludeSubfolders;
    }
}
