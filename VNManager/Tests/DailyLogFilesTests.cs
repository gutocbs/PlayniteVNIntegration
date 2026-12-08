using Launcher.Logging;

namespace Launcher.Tests;

public sealed class DailyLogFilesTests
{
    [Theory]
    [InlineData("vnmanager.log", "vnmanager-2026-12-07.log")]
    [InlineData("custom.log", "custom-2026-12-07.log")]
    public void ResolvePath_UsesBaseNameAndDate(string baseName, string expectedName)
    {
        using var files = new TemporaryFiles();

        var path = DailyLogFiles.ResolvePath(Path.Combine(files.DirectoryPath, baseName), new DateOnly(2026, 12, 7));

        Assert.Equal(Path.Combine(files.DirectoryPath, expectedName), path);
    }

    [Fact]
    public void ApplyRetention_PreservesNewestDatedLogsAndReservesActiveSlot()
    {
        using var files = new TemporaryFiles();
        var active = Path.Combine(files.DirectoryPath, "vnmanager-2026-12-07.log");
        Write(files, "vnmanager-2026-12-01.log");
        Write(files, "vnmanager-2026-12-02.log");
        Write(files, "vnmanager-2026-12-03.log");
        File.SetLastWriteTime(
            Path.Combine(files.DirectoryPath, "vnmanager-2026-12-01.log"),
            new DateTime(2020, 1, 1));

        var result = DailyLogFiles.ApplyRetention(active, 3);

        Assert.Equal(1, result.Deleted);
        Assert.Equal(0, result.Failed);
        Assert.False(File.Exists(Path.Combine(files.DirectoryPath, "vnmanager-2026-12-01.log")));
        Assert.True(File.Exists(Path.Combine(files.DirectoryPath, "vnmanager-2026-12-02.log")));
        Assert.True(File.Exists(Path.Combine(files.DirectoryPath, "vnmanager-2026-12-03.log")));
    }

    [Fact]
    public void ApplyRetention_LimitOneRemovesOlderLogsAndLeavesUnrelatedEntries()
    {
        using var files = new TemporaryFiles();
        var active = Path.Combine(files.DirectoryPath, "vnmanager-2026-12-07.log");
        Write(files, "vnmanager-2026-12-05.log");
        Write(files, "other-2026-12-01.log");
        Directory.CreateDirectory(Path.Combine(files.DirectoryPath, "vnmanager-2026-12-01.log"));
        Write(files, "vnmanager-not-a-date.log");

        var result = DailyLogFiles.ApplyRetention(active, 1);

        Assert.Equal(1, result.Deleted);
        Assert.Equal(0, result.Failed);
        Assert.True(File.Exists(Path.Combine(files.DirectoryPath, "other-2026-12-01.log")));
        Assert.True(Directory.Exists(Path.Combine(files.DirectoryPath, "vnmanager-2026-12-01.log")));
        Assert.True(File.Exists(Path.Combine(files.DirectoryPath, "vnmanager-not-a-date.log")));
    }

    [Fact]
    public void ApplyRetention_AtTheReservedLimitRemovesNothing()
    {
        using var files = new TemporaryFiles();
        var active = Path.Combine(files.DirectoryPath, "vnmanager-2026-12-07.log");
        var first = Path.Combine(files.DirectoryPath, "vnmanager-2026-12-05.log");
        var second = Path.Combine(files.DirectoryPath, "vnmanager-2026-12-06.log");
        Write(files, Path.GetFileName(first));
        Write(files, Path.GetFileName(second));

        var result = DailyLogFiles.ApplyRetention(active, 3);

        Assert.Equal(0, result.Deleted);
        Assert.Equal(0, result.Failed);
        Assert.True(File.Exists(first));
        Assert.True(File.Exists(second));
    }

    private static void Write(TemporaryFiles files, string name) =>
        File.WriteAllText(Path.Combine(files.DirectoryPath, name), name);
}
