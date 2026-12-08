namespace Launcher.Logging;

public sealed record LoggingOptions
{
    public const int DefaultMaxLogFiles = 14;

    public int MaxLogFiles { get; init; } = DefaultMaxLogFiles;
}
