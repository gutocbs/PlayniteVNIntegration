namespace VnManager.PlayniteInstallation.Importing;

public sealed record ArchiveImportOptions(
    string Folder,
    bool IncludeZip,
    bool IncludeRar,
    bool IncludeSevenZip,
    bool IncludeSubfolders)
{
    /// <summary>Returns the message to show for the first invalid option, or null when the search can start.</summary>
    public string? Validate(Func<string, bool> directoryExists)
    {
        if (directoryExists is null) throw new ArgumentNullException(nameof(directoryExists));
        if (string.IsNullOrWhiteSpace(Folder)) return "Selecione uma pasta.";
        if (!directoryExists(Folder)) return "A pasta selecionada não existe.";
        return IncludeZip || IncludeRar || IncludeSevenZip ? null : "Marque ao menos uma extensão.";
    }
}
