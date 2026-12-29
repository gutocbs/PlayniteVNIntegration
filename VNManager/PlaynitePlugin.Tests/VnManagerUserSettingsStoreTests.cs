using System;
using System.IO;
using VnManager.PlaynitePlugin.Importing;

namespace VnManager.PlaynitePlugin.Tests;

public sealed class VnManagerUserSettingsStoreTests : IDisposable
{
    private readonly string _path = Path.GetTempFileName();

    public void Dispose() => File.Delete(_path);

    [Fact]
    public void Missing_file_has_the_default_values() =>
        Assert.False(new VnManagerUserSettingsStore(_path + ".missing", () => null!, _ => { }).Load().AutomaticImport);

    [Fact]
    public void Empty_file_is_corrupted() =>
        Assert.Throws<InvalidDataException>(() => new VnManagerUserSettingsStore(_path, () => null!, _ => { }).Load());

    [Fact]
    public void Content_error_is_corruption_and_access_error_is_not()
    {
        Assert.Throws<InvalidDataException>(() => Store(new FormatException()).Load());
        Assert.Throws<IOException>(() => Store(new IOException()).Load());
        Assert.Throws<UnauthorizedAccessException>(() => Store(new UnauthorizedAccessException()).Load());
    }

    private VnManagerUserSettingsStore Store(Exception failure) => new(_path, () => throw failure, _ => { });
}
