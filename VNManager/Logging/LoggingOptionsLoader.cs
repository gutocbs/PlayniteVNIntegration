using System.Text.Json;

namespace Launcher.Logging;

public static class LoggingOptionsLoader
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static LoggingOptions LoadOrDefault(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return new LoggingOptions();
            }

            using var stream = File.OpenRead(Path.GetFullPath(path));
            var options = JsonSerializer.Deserialize<LoggingOptions>(stream, SerializerOptions);
            return options is { MaxLogFiles: >= 1 and <= 365 }
                ? options
                : new LoggingOptions();
        }
        catch
        {
            return new LoggingOptions();
        }
    }
}
