using Launcher.Logging;

namespace Launcher.Tests;

public sealed class AppLoggerTests
{
    [Fact]
    public void Write_EscapesMessageAndDataValues()
    {
        using var files = new TemporaryFiles();
        var logPath = Path.Combine(files.DirectoryPath, "vnmanager.log");

        new AppLogger("exec-1", logPath).Write(
            LogLevel.Info,
            "Component",
            "line1\nline2",
            new Dictionary<string, object?> { ["Path"] = "a;b\\c\nd", ["Missing"] = null });

        var line = Assert.Single(File.ReadAllLines(logPath));
        Assert.Contains("[INFO] [exec-1] [Component] line1\\nline2 | ", line);
        Assert.EndsWith(@"Path=a\;b\\c\nd; Missing=null", line);
    }

    [Fact]
    public void Write_DiscardsFailureWithoutCreatingPidFallback()
    {
        using var files = new TemporaryFiles();
        var basePath = Path.Combine(files.DirectoryPath, "logger-failure.log");
        var fallbackPath = Path.Combine(
            files.DirectoryPath,
            $"logger-failure.{Environment.ProcessId}.log");
        File.WriteAllText(basePath, "not a directory");
        File.Delete(fallbackPath);

        try
        {
            new AppLogger("exec-1", Path.Combine(basePath, "log.txt")).Write(
                LogLevel.Warning, "Component", "fallback message");

            Assert.False(File.Exists(fallbackPath));
        }
        finally
        {
            File.Delete(fallbackPath);
        }
    }
}
