using Launcher.Logging;

namespace Launcher.Tests;

public sealed class LoggingOptionsLoaderTests
{
    [Theory]
    [InlineData(null, LoggingOptions.DefaultMaxLogFiles)]
    [InlineData("{ \"MaxLogFiles\": 1 }", 1)]
    [InlineData("{ \"MaxLogFiles\": 365 }", 365)]
    [InlineData("{", LoggingOptions.DefaultMaxLogFiles)]
    [InlineData("{ \"MaxLogFiles\": 0 }", LoggingOptions.DefaultMaxLogFiles)]
    [InlineData("{ \"MaxLogFiles\": -1 }", LoggingOptions.DefaultMaxLogFiles)]
    [InlineData("{ \"MaxLogFiles\": 366 }", LoggingOptions.DefaultMaxLogFiles)]
    public void LoadOrDefault_ReturnsValidatedOptionsOrDefault(string? contents, int expectedMaxLogFiles)
    {
        using var files = new TemporaryFiles();
        var path = Path.Combine(files.DirectoryPath, "logging.json");
        if (contents is not null)
        {
            File.WriteAllText(path, contents);
        }

        var options = LoggingOptionsLoader.LoadOrDefault(path);

        Assert.Equal(expectedMaxLogFiles, options.MaxLogFiles);
    }
}
