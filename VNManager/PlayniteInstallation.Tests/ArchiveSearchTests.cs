using VnManager.PlayniteInstallation.Importing;

namespace VnManager.PlayniteInstallation.Tests;

public sealed class ArchiveSearchTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Finds_archives_in_every_folder()
    {
        _directory.Write(@"A\First.zip", "first");
        _directory.Write(@"B\Second.zip", "second");

        var result = Run("A", "B");

        Assert.Equal(["First", "Second"], result.Discovery.Candidates.Select(candidate => candidate.GameName));
        Assert.All(result.Discovery.Candidates, candidate => Assert.Equal(ArchiveFingerprint.Compute(candidate.InstallPath), candidate.Fingerprint));
        Assert.Equal(2, result.Discovery.FileCount);
    }

    [Theory]
    [InlineData("A", @"A\Sub")]
    [InlineData(@"A\Sub", "A")]
    [InlineData("A", @"a\")]
    public void Nested_folders_find_an_archive_once(string first, string second)
    {
        _directory.Write(@"A\Sub\Game.zip");

        var result = Run(first, second);

        Assert.Single(result.Discovery.Candidates);
        Assert.Equal(1, result.Discovery.FileCount);
    }

    [Fact]
    public void Hidden_subfolder_is_searched_when_it_is_listed()
    {
        _directory.Write(@"A\Hidden\Game.zip");
        File.SetAttributes(_directory.PathOf(@"A\Hidden"), FileAttributes.Directory | FileAttributes.Hidden);

        var result = Run("A", @"A\Hidden");

        Assert.Single(result.Discovery.Candidates);
        Assert.Equal(1, result.Discovery.FileCount);
    }

    [Fact]
    public void Folder_with_a_similar_name_is_not_nested()
    {
        _directory.Write(@"A\One.zip");
        _directory.Write(@"AB\Two.zip");

        Assert.Equal(2, Run("A", "AB").Discovery.Candidates.Count);
    }

    [Fact]
    public void Subfolder_is_searched_when_its_parent_excludes_subfolders()
    {
        _directory.Write(@"A\Sub\Game.zip");

        Assert.Single(Run(includeSubfolders: false, "A", @"A\Sub").Discovery.Candidates);
    }

    [Fact]
    public void Missing_folder_does_not_stop_the_others()
    {
        _directory.Write(@"B\Game.zip");

        var result = Run("Missing", "B");

        Assert.Equal(_directory.PathOf("Missing"), Assert.Single(result.FailedFolders).Key);
        Assert.Single(result.Discovery.Candidates);
    }

    [Fact]
    public void Unreadable_archive_is_reported_and_left_out()
    {
        _directory.Write(@"A\Good.zip");
        using var locked = new FileStream(_directory.Write(@"A\Locked.zip"), FileMode.Open, FileAccess.Read, FileShare.None);

        var result = Run("A");

        Assert.Equal("Good", Assert.Single(result.Discovery.Candidates).GameName);
        Assert.Equal("Locked", Assert.Single(result.UnreadableArchives).Key.GameName);
    }

    [Fact]
    public void Search_can_be_cancelled()
    {
        _directory.Write(@"A\Game.zip");

        Assert.Throws<OperationCanceledException>(() =>
            ArchiveSearch.Run([_directory.PathOf("A")], Options(true), new CancellationToken(canceled: true)));
    }

    private ArchiveSearchResult Run(params string[] folders) => Run(includeSubfolders: true, folders);

    private ArchiveSearchResult Run(bool includeSubfolders, params string[] folders) =>
        ArchiveSearch.Run(folders.Select(_directory.PathOf).ToArray(), Options(includeSubfolders), CancellationToken.None);

    private static ArchiveImportOptions Options(bool includeSubfolders) => new(string.Empty, true, true, true, includeSubfolders);
}
