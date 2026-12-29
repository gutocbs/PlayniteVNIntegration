using VnManager.PlayniteInstallation.Importing;

namespace VnManager.PlayniteInstallation.Tests;

public sealed class ArchiveFingerprintTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Renamed_or_moved_archive_keeps_its_fingerprint() =>
        Assert.Equal(Compute("Game.zip", Content(200_000)), Compute(@"Other\Renamed.rar", Content(200_000)));

    [Fact]
    public void Size_start_and_end_change_the_fingerprint()
    {
        var otherStart = Content(200_000);
        otherStart[0]++;
        var otherEnd = Content(200_000);
        otherEnd[199_999]++;

        // The larger file has the same first and last bytes.
        var larger = Content(200_000).Take(100_000).Concat(new byte[1]).Concat(Content(200_000).Skip(100_000)).ToArray();

        var fingerprints = new[] { Content(200_000), otherStart, otherEnd, larger }.Select((content, index) => Compute($"{index}.zip", content));

        Assert.Equal(4, fingerprints.Distinct().Count());
    }

    [Fact]
    public void Small_and_empty_files_have_a_fingerprint()
    {
        Assert.Equal(64, Compute("Empty.zip", []).Length);
        Assert.Equal(64, Compute("Small.zip", Content(10)).Length);
    }

    [Fact]
    public void Archive_open_for_writing_can_be_read()
    {
        var expected = Compute("Game.zip", Content(10));
        using var writer = new FileStream(_directory.PathOf("Game.zip"), FileMode.Open, FileAccess.Write, FileShare.ReadWrite);

        Assert.Equal(expected, ArchiveFingerprint.Compute(_directory.PathOf("Game.zip")));
    }

    private string Compute(string relativePath, byte[] content)
    {
        var path = _directory.Write(relativePath);
        File.WriteAllBytes(path, content);
        return ArchiveFingerprint.Compute(path);
    }

    private static byte[] Content(int length) => Enumerable.Range(0, length).Select(index => (byte)(index % 251)).ToArray();
}
