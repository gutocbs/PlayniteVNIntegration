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

    public IReadOnlyList<LibraryGame> FindByName(string name) => api.Database.Games
        .Where(game => string.Equals(game.Name, name, StringComparison.OrdinalIgnoreCase))
        .Select(game => new LibraryGame(game.Id, game.IsInstalled))
        .ToArray();

    public void AddUninstalled(string name, string archivePath)
    {
        var genre = api.Database.Genres.FirstOrDefault(item => string.Equals(item.Name, GenreName, StringComparison.OrdinalIgnoreCase))
            ?? api.Database.Genres.Add(GenreName);
        api.Database.Games.Add(new Game(name)
        {
            IsInstalled = false,
            InstallDirectory = archivePath,
            GenreIds = [genre.Id]
        });
    }

    public void UpdateInstallDirectory(Guid gameId, string archivePath)
    {
        var game = api.Database.Games.Get(gameId);
        game.InstallDirectory = archivePath;
        api.Database.Games.Update(game);
    }
}
