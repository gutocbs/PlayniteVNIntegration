using VnManager.PlayniteInstallation.Importing;

namespace VnManager.PlayniteInstallation.Tests;

public sealed class ArchiveImportRunTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly InMemoryLibrary _library = new();
    private readonly string _listPath;
    private readonly ArchiveImportRun _run;

    public ArchiveImportRunTests()
    {
        _listPath = _directory.PathOf("imported-archives.json");
        _run = new ArchiveImportRun(new ArchiveImportService(_library, (_, _) => { }, _ => true), new ImportedArchiveStore(_listPath));
    }

    public void Dispose() => _directory.Dispose();

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void Only_a_manual_run_restores_a_deleted_game(bool isManual, int expected)
    {
        _run.Apply(Discovery(), isManual: false);
        _library.Games.Clear();

        Assert.Equal(expected, _run.Apply(Discovery(), isManual).Summary.Imported);
        Assert.Equal(expected, _library.Games.Count);
    }

    [Fact]
    public void Automatic_run_leaves_an_invalid_list_untouched()
    {
        File.WriteAllText(_listPath, "{");

        Assert.Throws<InvalidDataException>(() => _run.Apply(Discovery(), isManual: false));

        Assert.Empty(_library.Games);
        Assert.Equal("{", File.ReadAllText(_listPath));
    }

    [Fact]
    public void Manual_run_backs_up_an_invalid_list()
    {
        File.WriteAllText(_listPath, "{");

        var result = _run.Apply(Discovery(), isManual: true);

        Assert.Equal((1, null), (result.Summary.Imported, result.SaveFailure));
        Assert.Equal("{", File.ReadAllText(_listPath + ".bak"));
        Assert.Equal(_library.Games.Single().Id, new ImportedArchiveStore(_listPath).Load()["fingerprint"]);
    }

    [Fact]
    public void Save_failure_is_returned_after_the_import()
    {
        File.WriteAllText(_listPath, """{"Archives":[]}""");
        File.SetAttributes(_listPath, FileAttributes.ReadOnly);

        var result = _run.Apply(Discovery(), isManual: false);

        Assert.Single(_library.Games);
        Assert.NotNull(result.SaveFailure);
    }

    [Fact]
    public void Unchanged_list_is_not_written()
    {
        _run.Apply(Discovery(), isManual: false);
        var written = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(_listPath, written);

        _run.Apply(Discovery(), isManual: false);

        Assert.Equal(written, File.GetLastWriteTimeUtc(_listPath));
    }

    private static ArchiveDiscoveryResult Discovery() => new(1, [new ArchiveCandidate("Game", @"K:\Game.zip", "fingerprint")]);
}
