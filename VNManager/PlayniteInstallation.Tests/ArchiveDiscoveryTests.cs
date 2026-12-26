using VnManager.PlayniteInstallation.Importing;

namespace VnManager.PlayniteInstallation.Tests;

public sealed class ArchiveDiscoveryTests : IDisposable
{
    [Fact]
    public void Folders_marked_as_system_are_searched()
    {
        // Windows sets this attribute on folders with a custom icon.
        using var directory = new TemporaryDirectory();
        directory.Write(@"Custom icon\Game.zip");
        File.SetAttributes(directory.PathOf("Custom icon"), FileAttributes.Directory | FileAttributes.System);

        var result = ArchiveDiscovery.Find(new ArchiveImportOptions(directory.Root, true, true, true, true), CancellationToken.None);

        Assert.Equal("Game", Assert.Single(result.Candidates).GameName);
    }

    private readonly TemporaryDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Rar_parts_use_the_lowest_part() =>
        AssertCandidates(["Game.part02.rar", "Game.part01.rar"], ("Game", "Game.part01.rar"));

    [Fact]
    public void Equal_part_numbers_use_path_order() =>
        AssertCandidates(["Game.part1.rar", "Game.part01.rar"], ("Game", "Game.part01.rar"));

    [Fact]
    public void Classic_zip_prefers_the_zip_file() =>
        AssertCandidates(["Game.z01", "Game.z02", "Game.zip"], ("Game", "Game.zip"));

    [Fact]
    public void Gapped_parts_use_the_lowest_available() =>
        AssertCandidates(
            ["Classic.z01", "Classic.z03", "Numbered.zip.001", "Numbered.zip.003", "Seven.7z.002", "Seven.7z.004"],
            ("Classic", "Classic.z01"),
            ("Numbered", "Numbered.zip.001"),
            ("Seven", "Seven.7z.002"));

    [Fact]
    public void Grouping_ignores_case()
    {
        Write("CaseGame.part02.rar", "casegame.PART01.RAR");

        var candidate = Assert.Single(Find().Candidates);

        Assert.Equal(_directory.PathOf("casegame.PART01.RAR"), candidate.InstallPath);
    }

    [Fact]
    public void Folder_and_format_keep_groups_separate() =>
        AssertCandidates(
            [@"A\Game.part1.rar", @"A\Game.part2.rar", @"A\Game.zip.001", @"B\Game.part1.rar", @"B\Game.7z.001"],
            ("Game", @"A\Game.part1.rar"),
            ("Game", @"A\Game.zip.001"),
            ("Game", @"B\Game.7z.001"),
            ("Game", @"B\Game.part1.rar"));

    [Fact]
    public void Out_of_range_rar_part_is_a_simple_archive() =>
        AssertCandidates(
            ["Huge.part9223372036854775808.rar", "Huge.z9223372036854775808"],
            ("Huge.part9223372036854775808", "Huge.part9223372036854775808.rar"));

    [Theory]
    [InlineData(true, false, false, "A,B,C", 3)]
    [InlineData(false, true, false, "D,E", 2)]
    [InlineData(false, false, true, "F,G", 2)]
    public void Format_filter_includes_its_parts(bool zip, bool rar, bool sevenZip, string expectedNames, int expectedFiles)
    {
        Write("A.zip", "B.z01", "C.zip.001", "D.rar", "E.part1.rar", "F.7z", "G.7z.001", "notes.txt");

        var result = Find(zip, rar, sevenZip);

        Assert.Equal(expectedNames.Split(','), result.Candidates.Select(candidate => candidate.GameName));
        Assert.Equal(expectedFiles, result.FileCount);
    }

    [Fact]
    public void File_count_includes_every_part()
    {
        Write("Game.part1.rar", "Game.part2.rar", "Other.zip");

        Assert.Equal(3, Find().FileCount);
    }

    [Theory]
    [InlineData(false, "Root")]
    [InlineData(true, "Root,Child")]
    public void Subfolders_are_optional(bool includeSubfolders, string expectedNames)
    {
        Write("Root.zip", @"sub\Child.zip");

        var result = Find(subfolders: includeSubfolders);

        Assert.Equal(expectedNames.Split(','), result.Candidates.Select(candidate => candidate.GameName));
    }

    [Fact]
    public void Hidden_entries_are_ignored()
    {
        Write("Hidden.zip", @"hidden\Child.zip");
        File.SetAttributes(_directory.PathOf("Hidden.zip"), FileAttributes.Hidden);
        File.SetAttributes(_directory.PathOf("hidden"), FileAttributes.Directory | FileAttributes.Hidden);

        Assert.Empty(Find().Candidates);
    }

    [Fact]
    public void Cancellation_stops_the_search()
    {
        Write("Game.zip");

        Assert.Throws<OperationCanceledException>(() =>
            ArchiveDiscovery.Find(Options(_directory.Root), new CancellationToken(canceled: true)));
    }

    [Fact]
    public void Missing_folder_throws() =>
        Assert.Throws<DirectoryNotFoundException>(() =>
            ArchiveDiscovery.Find(Options(_directory.PathOf("missing")), CancellationToken.None));

    [Fact]
    public void Options_are_validated_before_the_search()
    {
        Assert.Equal("Selecione uma pasta.", Options("").Validate(_ => true));
        Assert.Equal("A pasta selecionada não existe.", Options("K:\\x").Validate(_ => false));
        Assert.Equal("Marque ao menos uma extensão.", Options("K:\\x", false, false, false).Validate(_ => true));
        Assert.Null(Options("K:\\x").Validate(_ => true));
    }

    private void AssertCandidates(string[] files, params (string Name, string Path)[] expected)
    {
        Write(files);

        Assert.Equal(
            expected.Select(item => new ArchiveCandidate(item.Name, _directory.PathOf(item.Path))),
            Find().Candidates);
    }

    private void Write(params string[] files)
    {
        foreach (var file in files) _directory.Write(file);
    }

    private ArchiveDiscoveryResult Find(bool zip = true, bool rar = true, bool sevenZip = true, bool subfolders = true) =>
        ArchiveDiscovery.Find(Options(_directory.Root, zip, rar, sevenZip, subfolders), CancellationToken.None);

    private static ArchiveImportOptions Options(string folder, bool zip = true, bool rar = true, bool sevenZip = true, bool subfolders = true) =>
        new(folder, zip, rar, sevenZip, subfolders);
}
