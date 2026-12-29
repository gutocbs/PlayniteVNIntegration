using System;
using System.Globalization;
using System.IO;
using System.Linq;

namespace VnManager.PlaynitePlugin.Settings;

/// <summary>A folder with one log file for each day of use, named <c>prefix-yyyy-MM-dd.log</c>.</summary>
internal sealed class LogFolder(string directory, string filePrefix)
{
    public string Directory => directory;

    /// <summary>Returns null when there is no log. The folder may also have other files.</summary>
    public string FindLatest() => System.IO.Directory
        .EnumerateFiles(directory, filePrefix + "-*.log")
        .Where(path => DateTime.TryParseExact(
            Path.GetFileNameWithoutExtension(path).Substring(filePrefix.Length + 1),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out _))
        .OrderByDescending(path => path, StringComparer.OrdinalIgnoreCase)
        .FirstOrDefault();
}
