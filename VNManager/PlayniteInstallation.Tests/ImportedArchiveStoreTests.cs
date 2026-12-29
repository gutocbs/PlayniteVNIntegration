using VnManager.PlayniteInstallation.Importing;

namespace VnManager.PlayniteInstallation.Tests;

public sealed class ImportedArchiveStoreTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly ImportedArchiveStore _store;

    public ImportedArchiveStoreTests() => _store = new ImportedArchiveStore(_directory.PathOf("imported-archives.json"));

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Missing_file_is_an_empty_list() => Assert.Empty(_store.Load());

    [Fact]
    public void Saved_archives_are_loaded()
    {
        var archives = new Dictionary<string, Guid> { ["a"] = Guid.NewGuid(), ["b"] = Guid.NewGuid() };

        _store.Save(archives);
        _store.Save(archives);

        Assert.Equal(archives, _store.Load());
        Assert.Equal(["imported-archives.json"], Directory.GetFiles(_directory.Root).Select(Path.GetFileName));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"Archives":null}""")]
    [InlineData("""{"Archives":[null]}""")]
    [InlineData("""{"Archives":[{"Fingerprint":"a","GameId":"x"}]}""")]
    [InlineData("""{"Archives":[{"Fingerprint":"a"}]}""")]
    [InlineData("""{"Archives":[{"Fingerprint":"","GameId":"5797fb3c-66ca-4d0e-8a1d-5d7408ccb117"}]}""")]
    public void Invalid_file_is_rejected(string content)
    {
        _directory.Write("imported-archives.json", content);

        Assert.Throws<InvalidDataException>(() => _store.Load());
    }
}
