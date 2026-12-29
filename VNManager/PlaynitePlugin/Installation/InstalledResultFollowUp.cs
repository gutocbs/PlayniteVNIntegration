using System;
using System.IO;
using Playnite.SDK;
using VNInstallation.Protocol.Contracts;
using VnManager.PlayniteInstallation.Domain;

namespace VnManager.PlaynitePlugin.Installation;

/// <summary>Opens the requested folders and reports patch failures after an installation was applied.</summary>
internal sealed class InstalledResultFollowUp(Action<string, string> notify, Action<string> openDirectory, ILogger logger)
{
    public void Run(string gameName, InstalledGameResult result)
    {
        var failures = result.PatchFailures ?? Array.Empty<PatchFailure>();
        for (var index = 0; index < failures.Count; index++)
        {
            notify($"VNOrchestrator-patch-{result.RequestId}-{index}", PatchMessages.Failure(gameName, failures[index]));
        }

        var directories = result.DirectoriesToOpen ?? Array.Empty<string>();
        for (var index = 0; index < directories.Count; index++)
        {
            if (TryOpen(directories[index], result)) continue;
            notify($"VNOrchestrator-folder-{result.RequestId}-{index}", $"A pasta {directories[index]} não pôde ser aberta.");
        }
    }

    private bool TryOpen(string directory, InstalledGameResult result)
    {
        try
        {
            if (!IsGameDirectoryOrBeneath(directory, result.InstallationDirectory) || !Directory.Exists(directory))
            {
                logger.Warn($"VN Orchestrator result folder was not opened. RequestId='{result.RequestId}', Reason='missing or outside the game'.");
                return false;
            }
            openDirectory(Path.GetFullPath(directory));
            return true;
        }
        catch (Exception exception)
        {
            logger.Warn($"VN Orchestrator result folder was not opened. RequestId='{result.RequestId}', ExceptionType='{exception.GetType().Name}'.");
            return false;
        }
    }

    private static bool IsGameDirectoryOrBeneath(string directory, string gameDirectory)
    {
        if (!Path.IsPathRooted(directory)) return false;
        return WithSeparator(directory).StartsWith(WithSeparator(gameDirectory), StringComparison.OrdinalIgnoreCase);
    }

    private static string WithSeparator(string directory) =>
        Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
}
