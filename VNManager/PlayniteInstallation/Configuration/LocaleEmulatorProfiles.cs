using System.Xml;
using System.Xml.Linq;

namespace VnManager.PlayniteInstallation.Configuration;

public sealed record LocaleEmulatorProfile(string Id, string Name);

public static class LocaleEmulatorProfiles
{
    /// <summary>Reads the profiles stored beside Locale Emulator; returns none when they cannot be read.</summary>
    public static IReadOnlyList<LocaleEmulatorProfile> Read(string executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath)) return [];

        try
        {
            var directory = Path.GetDirectoryName(executablePath);
            if (string.IsNullOrEmpty(directory)) return [];

            using var stream = File.OpenRead(Path.Combine(directory, "LEConfig.xml"));
            return XDocument.Load(stream)
                .Descendants("Profile")
                .Select(profile => new LocaleEmulatorProfile((string?)profile.Attribute("Guid") ?? string.Empty, (string?)profile.Attribute("Name") ?? string.Empty))
                .Where(profile => !string.IsNullOrWhiteSpace(profile.Id))
                .ToArray();
        }
        catch (Exception exception) when (exception is IOException
                                           || exception is UnauthorizedAccessException
                                           || exception is ArgumentException
                                           || exception is NotSupportedException
                                           || exception is XmlException)
        {
            return [];
        }
    }
}
