using System;
using System.IO;
using VnManager.PlaynitePlugin.Importing;

namespace VnManager.PlaynitePlugin.Tests;

public sealed class VnManagerUserSettingsStoreTests : IDisposable
{
    private readonly string _path = Path.GetTempFileName();
    private int _saves;

    public void Dispose()
    {
        File.Delete(_path);
        File.Delete(_path + ".bak");
    }

    [Fact]
    public void Missing_file_has_the_default_values()
    {
        File.Delete(_path);

        Assert.False(Store(() => null!).Load(out var wasRecreated).AutomaticImport);
        Assert.Equal((false, 0), (wasRecreated, _saves));
    }

    [Fact]
    public void Empty_file_is_recreated()
    {
        Store(() => null!).Load(out var wasRecreated);

        Assert.Equal((true, 1), (wasRecreated, _saves));
    }

    [Fact]
    public void Corrupted_file_is_recreated_after_a_copy()
    {
        File.WriteAllText(_path, "{ broken");

        Store(() => throw new FormatException()).Load(out var wasRecreated);

        Assert.Equal((true, 1), (wasRecreated, _saves));
        Assert.Equal("{ broken", File.ReadAllText(_path + ".bak"));
    }

    [Fact]
    public void File_in_use_is_not_recreated()
    {
        Assert.Throws<IOException>(() => Store(() => throw new IOException()).Load(out _));
        Assert.Throws<UnauthorizedAccessException>(() => Store(() => throw new UnauthorizedAccessException()).Load(out _));

        Assert.Equal(0, _saves);
        Assert.False(File.Exists(_path + ".bak"));
    }

    private VnManagerUserSettingsStore Store(Func<VnManagerUserSettings> load) => new(_path, load, _ => _saves++);
}
