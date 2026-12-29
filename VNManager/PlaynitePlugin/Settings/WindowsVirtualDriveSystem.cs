using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using VnManager.PlayniteInstallation.VirtualDrives;

namespace VnManager.PlaynitePlugin.Settings;

internal sealed class WindowsVirtualDriveSystem : IVirtualDriveSystem
{
    private const string DeviceMarker = "VEN_ELBY&PROD_CLONEDRIVE";
    private const int ElevationDeclined = 1223;
    private static readonly TimeSpan LetterTimeout = TimeSpan.FromMinutes(1);
    private static bool _isLibraryReady;

    // Only success is remembered: VirtualCloneDrive may be installed while Playnite is open.
    public bool CanChangeCount => _isLibraryReady || (_isLibraryReady = InitializeLibrary());

    public IReadOnlyList<VirtualDrive> GetDrives()
    {
        using var searcher = new ManagementObjectSearcher("SELECT PNPDeviceID, Drive, SCSITargetId FROM Win32_CDROMDrive");
        using var devices = searcher.Get();
        var drives = new List<VirtualDrive>();
        foreach (var device in devices)
        {
            using (device)
            {
                var id = device["PNPDeviceID"] as string;
                if (id is null || id.IndexOf(DeviceMarker, StringComparison.OrdinalIgnoreCase) < 0 || device["SCSITargetId"] is not { } target) continue;

                var letter = ToLetter(device["Drive"] as string);
                drives.Add(new VirtualDrive(
                    Convert.ToInt32(target, CultureInfo.InvariantCulture),
                    letter,
                    letter is not null && Directory.Exists($"{letter}:\\")));
            }
        }

        return drives.OrderBy(drive => drive.Index).ToArray();
    }

    public IReadOnlyCollection<char> GetUsedLetters() =>
        DriveInfo.GetDrives().Select(drive => char.ToUpperInvariant(drive.Name[0])).ToArray();

    public void SetCount(int count)
    {
        if (!CanChangeCount) throw new InvalidOperationException("ElbyVCD.dll is not available.");
        if (VCCDSetDrives(count) != 1) throw new InvalidOperationException("VirtualCloneDrive refused the number of drives.");
    }

    public void AssignLetters(IReadOnlyDictionary<int, char> letters)
    {
        var script = Convert.ToBase64String(Encoding.Unicode.GetBytes(DriveLetterScript.Create(letters)));
        var startInfo = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"),
            Arguments = $"-NoProfile -NonInteractive -EncodedCommand {script}",
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden
        };
        try
        {
            using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("The drive letter script did not start.");
            if (!process.WaitForExit((int)LetterTimeout.TotalMilliseconds)) throw new TimeoutException("The drive letter script did not finish.");
            if (process.ExitCode != 0) throw new InvalidOperationException($"The drive letter script failed with exit code {process.ExitCode}.");
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode == ElevationDeclined)
        {
            throw new OperationCanceledException("Administrator permission was declined.", exception);
        }
    }

    private static char? ToLetter(string drive) =>
        drive is { Length: 2 } && drive[1] == ':' ? char.ToUpperInvariant(drive[0]) : null;

    // The library is 32-bit, like Playnite, and is not documented by its vendor.
    private static bool InitializeLibrary()
    {
        try
        {
            return !Environment.Is64BitProcess && VCCDInit(1) == 1;
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            return false;
        }
    }

    [DllImport("ElbyVCD.dll", CallingConvention = CallingConvention.Cdecl)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int VCCDInit(int version);

    [DllImport("ElbyVCD.dll", CallingConvention = CallingConvention.Cdecl)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int VCCDSetDrives(int count);
}
