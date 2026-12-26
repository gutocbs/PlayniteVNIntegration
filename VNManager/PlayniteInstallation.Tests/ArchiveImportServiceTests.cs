using VnManager.PlayniteInstallation.Importing;

namespace VnManager.PlayniteInstallation.Tests;

public sealed class ArchiveImportServiceTests
{
    private readonly InMemoryLibrary _library = new();
    private readonly List<string> _reportedFailures = [];

    [Fact]
    public void Import_adds_new_games_and_skips_existing_names()
    {
        _library.Add("game", isInstalled: false, @"D:\old.zip");

        var summary = Service().Import(Discovery("Game", "New"));

        Assert.Equal(new ImportSummary(2, 1, 1, 0), summary);
        Assert.Equal(@"D:\old.zip", _library.PathOf("game"));
        Assert.Equal(@"K:\1\New.zip", _library.PathOf("New"));
    }

    [Fact]
    public void Import_creates_one_game_for_a_name_found_in_two_folders()
    {
        var summary = Service().Import(Discovery("Game", "GAME"));

        Assert.Equal(new ImportSummary(2, 1, 1, 0), summary);
        Assert.Single(_library.Games);
    }

    [Fact]
    public void Import_continues_after_a_failure()
    {
        _library.FailingName = "Bad";

        var summary = Service().Import(Discovery("Bad", "Good"));

        Assert.Equal(new ImportSummary(2, 1, 0, 1), summary);
        Assert.Equal(["Bad"], _reportedFailures);
    }

    [Fact]
    public void Update_changes_only_a_single_uninstalled_match()
    {
        _library.Add("Pending", isInstalled: false, "old");
        _library.Add("Installed", isInstalled: true, @"D:\Installed");
        _library.Add("Twice", isInstalled: true, "first");
        _library.Add("Twice", isInstalled: false, "second");

        var summary = Service().UpdatePaths(Discovery("Pending", "Installed", "Twice", "Missing"));

        Assert.Equal(4, summary.Found);
        Assert.Equal(1, summary.Updated);
        Assert.Equal(["Installed"], summary.AlreadyInstalled);
        Assert.Equal(["Twice"], summary.Duplicates);
        Assert.Equal(["Missing"], summary.NotFound);
        Assert.Equal([@"K:\0\Pending.zip", @"D:\Installed", "first", "second"], _library.Games.Select(game => game.Path));
    }

    [Fact]
    public void Update_continues_after_a_failure()
    {
        _library.Add("Bad", isInstalled: false, "old");
        _library.Add("Good", isInstalled: false, "old");
        _library.FailingName = "Bad";

        var summary = Service().UpdatePaths(Discovery("Bad", "Good"));

        Assert.Equal((1, 1), (summary.Updated, summary.Failed));
        Assert.Equal(["Bad"], _reportedFailures);
        Assert.Equal(@"K:\1\Good.zip", _library.PathOf("Good"));
    }

    [Fact]
    public void Summaries_list_every_counter_and_the_games_that_need_attention()
    {
        Assert.Equal(
            "Importação concluída.\n\nEncontrados: 4\nImportados: 2\nIgnorados: 1\nFalhas: 1",
            new ImportSummary(4, 2, 1, 1).ToMessage());
        Assert.Equal(
            "Atualização concluída.\n\nArquivos encontrados: 4\nAtualizados: 1\nNão encontrados: 1\nNomes duplicados: 1\nIgnorados (já instalados): 1\nFalhas: 0\n\nNão encontrados:\nA\n\nDuplicados:\nB\n\nJá instalados:\nC",
            new UpdateSummary(4, 1, ["A"], ["B"], ["C"], 0).ToMessage());
        Assert.EndsWith("Falhas: 0", new UpdateSummary(1, 1, [], [], [], 0).ToMessage());
    }

    private ArchiveImportService Service() => new(_library, (candidate, _) => _reportedFailures.Add(candidate.GameName));

    private static ArchiveDiscoveryResult Discovery(params string[] names) => new(
        names.Length,
        names.Select((name, index) => new ArchiveCandidate(name, $@"K:\{index}\{name}.zip")).ToArray());

    private sealed class InMemoryLibrary : IArchiveGameLibrary
    {
        public List<StoredGame> Games { get; } = [];

        public string? FailingName { get; set; }

        public void Add(string name, bool isInstalled, string path) => Games.Add(new StoredGame(Guid.NewGuid(), name, isInstalled, path));

        public string PathOf(string name) => Games.Single(game => game.Name == name).Path;

        public IReadOnlyList<LibraryGame> FindByName(string name) => Games
            .Where(game => string.Equals(game.Name, name, StringComparison.OrdinalIgnoreCase))
            .Select(game => new LibraryGame(game.Id, game.IsInstalled))
            .ToArray();

        public void AddUninstalled(string name, string archivePath)
        {
            ThrowIfConfigured(name);
            Add(name, isInstalled: false, archivePath);
        }

        public void UpdateInstallDirectory(Guid gameId, string archivePath)
        {
            var index = Games.FindIndex(game => game.Id == gameId);
            ThrowIfConfigured(Games[index].Name);
            Games[index] = Games[index] with { Path = archivePath };
        }

        private void ThrowIfConfigured(string name)
        {
            if (name == FailingName) throw new InvalidOperationException("Configured failure.");
        }
    }

    private sealed record StoredGame(Guid Id, string Name, bool IsInstalled, string Path);
}
