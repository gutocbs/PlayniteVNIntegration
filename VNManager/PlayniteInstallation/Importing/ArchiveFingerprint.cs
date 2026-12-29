using System.Security.Cryptography;

namespace VnManager.PlayniteInstallation.Importing;

/// <summary>Identifies an archive by its size, start and end, because reading whole archives takes hours.</summary>
public static class ArchiveFingerprint
{
    private const int SampleLength = 64 * 1024;

    public static string Compute(string path)
    {
        // A file open for writing is rejected, because a download in progress would get a temporary fingerprint.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var length = stream.Length;
        hash.AppendData(GetLittleEndianBytes(length));
        AppendSample(stream, hash);
        stream.Position = Math.Max(0, length - SampleLength);
        AppendSample(stream, hash);
        return BitConverter.ToString(hash.GetHashAndReset()).Replace("-", string.Empty).ToLowerInvariant();
    }

    private static byte[] GetLittleEndianBytes(long value)
    {
        var bytes = BitConverter.GetBytes(value);
        if (!BitConverter.IsLittleEndian) Array.Reverse(bytes);
        return bytes;
    }

    private static void AppendSample(Stream stream, IncrementalHash hash)
    {
        var buffer = new byte[SampleLength];
        var total = 0;
        int read;
        while (total < buffer.Length && (read = stream.Read(buffer, total, buffer.Length - total)) > 0) total += read;
        hash.AppendData(buffer, 0, total);
    }
}
