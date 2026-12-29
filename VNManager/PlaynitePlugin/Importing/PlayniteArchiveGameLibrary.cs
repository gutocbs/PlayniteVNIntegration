using System;
using System.Collections.Generic;
using System.Linq;
using Playnite.SDK;
using Playnite.SDK.Models;
using VnManager.PlayniteInstallation.Importing;

namespace VnManager.PlaynitePlugin.Importing;

internal sealed class PlayniteArchiveGameLibrary(IPlayniteAPI api) : IArchiveGameLibrary
{
    // InstallEligibility only accepts games of this genre.
    private const string GenreName = "Visual Novel";

    public LibraryGame Find(Guid gameId) => api.Database.Games.Get(gameId) is { } game ? ToLibraryGame(game) : null;

    public LibraryGame FindUninstalledByPath(string archivePath) => api.Database.Games
        .Where(game => !game.IsInstalled && string.Equals(game.InstallDirectory, archivePath, StringComparison.OrdinalIgnoreCase))
        .Select(ToLibraryGame)
        .FirstOrDefault();

    public IReadOnlyList<LibraryGame> FindByName(string name) => api.Database.Games
        .Where(game => string.Equals(game.Name, name, StringComparison.OrdinalIgnoreCase))
        .Select(ToLibraryGame)
        .ToArray();

    public Guid AddUninstalled(string name, string archivePath)
    {
        var genre = api.Database.Genres.FirstOrDefault(item => string.Equals(item.Name, GenreName, StringComparison.OrdinalIgnoreCase))
            ?? api.Database.Genres.Add(GenreName);
        var game = new Game(name)
        {
            IsInstalled = false,
            InstallDirectory = archivePath,
            GenreIds = [genre.Id]
        };
        api.Database.Games.Add(game);
        return game.Id;
    }

    public void UpdateInstallDirectory(Guid gameId, string archivePath)
    {
        var game = api.Database.Games.Get(gameId);
        game.InstallDirectory = archivePath;
        api.Database.Games.Update(game);
    }

    private static LibraryGame ToLibraryGame(Game game) => new(game.Id, game.IsInstalled, game.InstallDirectory);
}
