using VnManager.PlayniteInstallation.Configuration;

namespace VnManager.PlayniteInstallation.Tests;

public sealed class LocaleEmulatorProfilesTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Profiles_are_read_beside_the_executable()
    {
        _directory.Write("LEConfig.xml", """
            <?xml version="1.0" encoding="utf-8"?>
            <LEConfig><Profiles>
              <Profile Name="Run in Japanese" Guid="id-1" MainMenu="true"><Location>ja-JP</Location></Profile>
              <Profile Name="日本語" Guid="id-2" />
              <Profile Name="No identifier" />
            </Profiles></LEConfig>
            """);

        Assert.Equal(
            [new LocaleEmulatorProfile("id-1", "Run in Japanese"), new LocaleEmulatorProfile("id-2", "日本語")],
            LocaleEmulatorProfiles.Read(_directory.PathOf("LEProc.exe")));
    }

    [Fact]
    public void Unreadable_profiles_return_none()
    {
        Assert.Empty(LocaleEmulatorProfiles.Read(string.Empty));
        Assert.Empty(LocaleEmulatorProfiles.Read("a\0b"));
        Assert.Empty(LocaleEmulatorProfiles.Read(_directory.PathOf("LEProc.exe")));

        _directory.Write("LEConfig.xml", "<broken");
        Assert.Empty(LocaleEmulatorProfiles.Read(_directory.PathOf("LEProc.exe")));
    }
}
