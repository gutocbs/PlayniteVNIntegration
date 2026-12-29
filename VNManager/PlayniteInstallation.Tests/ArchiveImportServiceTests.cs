using VnManager.PlayniteInstallation.Importing;

namespace VnManager.PlayniteInstallation.Tests;

public sealed class ArchiveImportServiceTests
{
    private readonly InMemoryLibrary _library = new();
    private readonly List<string> _reportedFailures = [];
    private readonly Dictionary<string, Guid> _imported = [];
    private readonly HashSet<string> _existingFiles = [];

    [Fact]
    public void Import_adds_new_games_and_skips_existing_names()
    {
        _library.Add("game", isInstalled: false, @"D:\old.zip");
        _existingFiles.Add(@"D:\old.zip");

        var summary = Import(Discovery("Game", "New"));

        Assert.Equal(new ImportSummary(2, 1, 0, 1, 0), summary);
        Assert.Equal(@"D:\old.zip", _library.PathOf("game"));
        Assert.Equal(@"K:\1\New.zip", _library.PathOf("New"));
    }

    [Fact]
    public void Import_creates_one_game_for_a_name_found_in_two_folders()
    {
        _existingFiles.Add(@"K:\0\Game.zip");

        var summary = Import(Discovery("Game", "GAME"));

        Assert.Equal(new ImportSummary(2, 1, 0, 1, 0), summary);
        Assert.Single(_library.Games);
    }

    [Fact]
    public void Import_continues_after_a_failure()
    {
        _library.FailingName = "Bad";

        var summary = Import(Discovery("Bad", "Good"));

        Assert.Equal(new ImportSummary(2, 1, 0, 0, 1), summary);
        Assert.Equal(["Bad"], _reportedFailures);
        Assert.Equal(["Good"], _imported.Keys);
    }

    [Fact]
    public void Renamed_game_is_not_created_again()
    {
        _imported["Game"] = _library.Add("Renamed", isInstalled: false, @"K:\0\Game.zip");
        _existingFiles.Add(@"K:\0\Game.zip");

        Assert.Equal(new ImportSummary(1, 0, 0, 1, 0), Import(Discovery("Game")));
        Assert.Single(_library.Games);
    }

    [Fact]
    public void Deleted_game_does_not_return_automatically()
    {
        var deletedId = Guid.NewGuid();
        _imported["Game"] = deletedId;

        Assert.Equal(new ImportSummary(1, 0, 0, 1, 0), Import(Discovery("Game"), restoresDeletedGames: false));
        Assert.Empty(_library.Games);
        Assert.Equal(deletedId, _imported["Game"]);
    }

    [Fact]
    public void Manual_import_restores_a_deleted_game()
    {
        _imported["Game"] = Guid.NewGuid();

        Assert.Equal(new ImportSummary(1, 1, 0, 0, 0), Import(Discovery("Game"), restoresDeletedGames: true));
        Assert.Equal(Assert.Single(_library.Games).Id, _imported["Game"]);
    }

    [Theory]
    [InlineData(false, @"K:\0\Game.zip")]
    [InlineData(true, @"D:\old.zip")]
    public void Path_changes_only_when_the_former_archive_is_gone(bool formerExists, string expected)
    {
        _imported["Game"] = _library.Add("Renamed", isInstalled: false, @"D:\old.zip");
        if (formerExists) _existingFiles.Add(@"D:\old.zip");

        var summary = Import(Discovery("Game"));

        Assert.Equal(expected, _library.PathOf("Renamed"));
        Assert.Equal(formerExists ? new ImportSummary(1, 0, 0, 1, 0) : new ImportSummary(1, 0, 1, 0, 0), summary);
    }

    [Fact]
    public void Archive_in_a_disconnected_drive_may_exist()
    {
        using var directory = new TemporaryDirectory();
        var usedDrives = DriveInfo.GetDrives().Select(drive => drive.Name[0]).ToArray();
        var freeDrive = Enumerable.Range('D', 23).Select(letter => (char)letter).First(letter => !usedDrives.Contains(letter));

        Assert.True(ArchiveImportService.MayExist($@"{freeDrive}:\VN\Game.zip"));
        Assert.True(ArchiveImportService.MayExist(directory.Write("Game.zip")));
        Assert.False(ArchiveImportService.MayExist(directory.PathOf("Missing.zip")));
        Assert.False(ArchiveImportService.MayExist(directory.PathOf(@"Missing\Game.zip")));
    }

    [Fact]
    public void Installed_game_keeps_its_folder()
    {
        _imported["Game"] = _library.Add("Game", isInstalled: true, @"D:\Games\Game.zip");

        Import(Discovery("Game"));

        Assert.Equal(@"D:\Games\Game.zip", _library.PathOf("Game"));
    }

    [Fact]
    public void Unknown_archive_is_linked_by_path_before_name()
    {
        _library.Add("Game", isInstalled: true, @"D:\Games\Game");
        var renamedId = _library.Add("Renamed", isInstalled: false, @"k:\0\game.zip");
        _existingFiles.Add(@"k:\0\game.zip");

        Import(Discovery("Game"));

        Assert.Equal(2, _library.Games.Count);
        Assert.Equal(renamedId, _imported["Game"]);
    }

    [Fact]
    public void Finished_download_does_not_repeat_the_game()
    {
        Import(Discovery(new ArchiveCandidate("Game", @"K:\Game.zip", "partial")));
        var id = _library.Games.Single().Id;
        _library.Rename(id, "Renamed");
        _existingFiles.Add(@"K:\Game.zip");

        Import(Discovery(new ArchiveCandidate("Game", @"K:\Game.zip", "complete")));

        Assert.Single(_library.Games);
        Assert.Equal((id, id), (_imported["partial"], _imported["complete"]));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(@"C:\Steam\Game")]
    public void Game_from_another_store_keeps_its_directory(string? directory)
    {
        var id = _library.Add("Game", isInstalled: false, directory!);

        Import(Discovery("Game"));

        Assert.Equal(directory, _library.PathOf("Game"));
        Assert.Equal(id, _imported["Game"]);
    }

    [Fact]
    public void Identical_archives_create_one_game()
    {
        _existingFiles.Add(@"K:\A.zip");

        var summary = Import(Discovery(new ArchiveCandidate("A", @"K:\A.zip", "same"), new ArchiveCandidate("B", @"K:\B.zip", "same")));

        Assert.Equal(new ImportSummary(2, 1, 0, 1, 0), summary);
        Assert.Equal(@"K:\A.zip", Assert.Single(_library.Games).Path);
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
            "Importação concluída.\n\nEncontrados: 5\nImportados: 2\nCaminhos atualizados: 1\nIgnorados: 1\nFalhas: 1",
            new ImportSummary(5, 2, 1, 1, 1).ToMessage());
        Assert.Equal(
            "Atualização concluída.\n\nArquivos encontrados: 4\nAtualizados: 1\nNão encontrados: 1\nNomes duplicados: 1\nIgnorados (já instalados): 1\nFalhas: 0\n\nNão encontrados:\nA\n\nDuplicados:\nB\n\nJá instalados:\nC",
            new UpdateSummary(4, 1, ["A"], ["B"], ["C"], 0).ToMessage());
        Assert.EndsWith("Falhas: 0", new UpdateSummary(1, 1, [], [], [], 0).ToMessage());
    }

    private ArchiveImportService Service() => new(_library, (candidate, _) => _reportedFailures.Add(candidate.GameName), _existingFiles.Contains);

    private ImportSummary Import(ArchiveDiscoveryResult discovery, bool restoresDeletedGames = false) =>
        Service().Import(discovery, _imported, restoresDeletedGames);

    private static ArchiveDiscoveryResult Discovery(params ArchiveCandidate[] candidates) => new(candidates.Length, candidates);

    private static ArchiveDiscoveryResult Discovery(params string[] names) => new(
        names.Length,
        names.Select((name, index) => new ArchiveCandidate(name, $@"K:\{index}\{name}.zip", name)).ToArray());
}
