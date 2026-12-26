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

    internal ArchiveImportOptions ToImportOptions() =>
        new(ImportFolder ?? string.Empty, ImportZip, ImportRar, ImportSevenZip, ImportSubfolders);

    internal static VnManagerUserSettings From(ArchiveImportOptions options) => new()
    {
        ImportFolder = options.Folder,
        ImportZip = options.IncludeZip,
        ImportRar = options.IncludeRar,
        ImportSevenZip = options.IncludeSevenZip,
        ImportSubfolders = options.IncludeSubfolders
    };
}
