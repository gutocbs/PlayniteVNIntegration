namespace VnManager.PlayniteInstallation.Importing;

public sealed record ImportSummary(int Found, int Imported, int Moved, int Skipped, int Failed)
{
    public string ToMessage() =>
        $"Importação concluída.\n\nEncontrados: {Found}\nImportados: {Imported}\nCaminhos atualizados: {Moved}\nIgnorados: {Skipped}\nFalhas: {Failed}";
}

public sealed record UpdateSummary(
    int Found,
    int Updated,
    IReadOnlyList<string> NotFound,
    IReadOnlyList<string> Duplicates,
    IReadOnlyList<string> AlreadyInstalled,
    int Failed)
{
    public string ToMessage() =>
        $"Atualização concluída.\n\nArquivos encontrados: {Found}\nAtualizados: {Updated}\nNão encontrados: {NotFound.Count}\n"
        + $"Nomes duplicados: {Duplicates.Count}\nIgnorados (já instalados): {AlreadyInstalled.Count}\nFalhas: {Failed}"
        + ListNames("Não encontrados", NotFound)
        + ListNames("Duplicados", Duplicates)
        + ListNames("Já instalados", AlreadyInstalled);

    private static string ListNames(string title, IReadOnlyList<string> names) =>
        names.Count == 0 ? string.Empty : $"\n\n{title}:\n{string.Join("\n", names)}";
}
