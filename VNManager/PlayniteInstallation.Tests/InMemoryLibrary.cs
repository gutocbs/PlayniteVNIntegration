using VnManager.PlayniteInstallation.Importing;

namespace VnManager.PlayniteInstallation.Tests;

internal sealed record StoredGame(Guid Id, string Name, bool IsInstalled, string Path);

internal sealed class InMemoryLibrary : IArchiveGameLibrary
{
    public List<StoredGame> Games { get; } = [];

    public string? FailingName { get; set; }

    public Guid Add(string name, bool isInstalled, string path)
    {
        var game = new StoredGame(Guid.NewGuid(), name, isInstalled, path);
        Games.Add(game);
        return game.Id;
    }

    public void Rename(Guid id, string name)
    {
        var index = Games.FindIndex(game => game.Id == id);
        Games[index] = Games[index] with { Name = name };
    }

    public string PathOf(string name) => Games.Single(game => game.Name == name).Path;

    public LibraryGame? Find(Guid gameId) => Games.Where(game => game.Id == gameId).Select(ToLibraryGame).FirstOrDefault();

    public LibraryGame? FindUninstalledByPath(string archivePath) => Games
        .Where(game => !game.IsInstalled && string.Equals(game.Path, archivePath, StringComparison.OrdinalIgnoreCase))
        .Select(ToLibraryGame)
        .FirstOrDefault();

    public IReadOnlyList<LibraryGame> FindByName(string name) => Games
        .Where(game => string.Equals(game.Name, name, StringComparison.OrdinalIgnoreCase))
        .Select(ToLibraryGame)
        .ToArray();

    public Guid AddUninstalled(string name, string archivePath)
    {
        ThrowIfConfigured(name);
        return Add(name, isInstalled: false, archivePath);
    }

    public void UpdateInstallDirectory(Guid gameId, string archivePath)
    {
        var index = Games.FindIndex(game => game.Id == gameId);
        ThrowIfConfigured(Games[index].Name);
        Games[index] = Games[index] with { Path = archivePath };
    }

    private static LibraryGame ToLibraryGame(StoredGame game) => new(game.Id, game.IsInstalled, game.Path);

    private void ThrowIfConfigured(string name)
    {
        if (name == FailingName) throw new InvalidOperationException("Configured failure.");
    }
}
