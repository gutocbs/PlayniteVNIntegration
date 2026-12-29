using System;
using System.IO;
using VnManager.PlaynitePlugin.Settings;

namespace VnManager.PlaynitePlugin.Tests;

public sealed class LogFolderTests : IDisposable
{
    private readonly string _directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "VnManager.Tests." + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void Latest_log_ignores_other_files()
    {
        foreach (var name in new[] { "vnmanager-2026-12-28.log", "vnmanager-2026-12-29.log", "vnmanager-x.log", "vnmanager-2026-12-30.txt", "launcher.log", "vnmanager.dll", "zother-2026-12-31.log" })
        {
            File.WriteAllText(Path.Combine(_directory, name), string.Empty);
        }

        Assert.Equal(Path.Combine(_directory, "vnmanager-2026-12-29.log"), new LogFolder(_directory, "vnmanager").FindLatest());
    }

    [Fact]
    public void Folder_without_logs_has_no_latest_log() => Assert.Null(new LogFolder(_directory, "vnmanager").FindLatest());
}
