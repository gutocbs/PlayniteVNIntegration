namespace VnManager.PlayniteInstallation.Domain;

public static class ForwardableArchivePath
{
    public static bool IsSupported(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var fileName = Path.GetFileName(path);
        if (fileName.EndsWith(".rar", StringComparison.OrdinalIgnoreCase)
            || fileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
            || fileName.EndsWith(".7z", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (fileName.Length >= 4
            && fileName[fileName.Length - 4] is '.'
            && fileName[fileName.Length - 3] is 'z' or 'Z'
            && fileName[fileName.Length - 2] is >= '0' and <= '9'
            && fileName[fileName.Length - 1] is >= '0' and <= '9')
        {
            return true;
        }

        return HasNumericSuffix(fileName, ".zip.") || HasNumericSuffix(fileName, ".7z.");
    }

    private static bool HasNumericSuffix(string fileName, string marker)
    {
        var markerIndex = fileName.LastIndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (markerIndex < 0 || markerIndex + marker.Length == fileName.Length)
        {
            return false;
        }

        for (var index = markerIndex + marker.Length; index < fileName.Length; index++)
        {
            if (fileName[index] is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }
}
