using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using VnManager.PlaynitePlugin.Settings;

namespace VnManager.PlaynitePlugin.Tests;

public sealed class DriveLetterScriptTests
{
    [Fact]
    public void Script_receives_only_indexes_and_letters() =>
        Assert.Contains("$target = @{ 0 = 'V'; 14 = 'K' }", DriveLetterScript.Create(new Dictionary<int, char> { [0] = 'V', [14] = 'K' }));

    [Theory]
    [InlineData(-1, 'K')]
    [InlineData(15, 'K')]
    [InlineData(0, 'B')]
    [InlineData(0, 'k')]
    [InlineData(0, '\'')]
    public void Other_values_are_rejected(int index, char letter) =>
        Assert.Throws<ArgumentException>(() => DriveLetterScript.Create(new Dictionary<int, char> { [index] = letter }));

    // K: and V: are volumes in memory; X: refuses a volume with an error, Y: without one, and Z: also blocks the old letters.
    [Theory]
    [InlineData('V', 'K', "exit 0; K=1 V=0")]
    [InlineData('L', 'V', "exit 0; L=0 V=1")]
    [InlineData('L', 'X', "exit 1; K=0 V=1")]
    [InlineData('L', 'Y', "exit 1; K=0 V=1")]
    [InlineData('L', 'Z', "exit 3; ")]
    public void Letters_change_together_or_return_to_the_original(char first, char second, string expected) =>
        Assert.Equal(expected, RunWithFakeVolumes(DriveLetterScript.Create(new Dictionary<int, char> { [0] = first, [1] = second })));

    private static string RunWithFakeVolumes(string script)
    {
        const string RealProgram = "$mountvol = Join-Path ([Environment]::SystemDirectory) 'mountvol.exe'";
        // Without this check the script could reach the real volumes.
        Assert.Contains(RealProgram, script);
        Assert.DoesNotContain("mountvol.exe", script.Replace(RealProgram, string.Empty));
        var fake = """
            $global:volumes = @{ 'K:' = '\\?\Volume{0}\'; 'V:' = '\\?\Volume{1}\' }
            $global:blocked = $false
            function Get-CimInstance {
                [pscustomobject]@{ PNPDeviceID = 'SCSI\CDROM&VEN_ELBY&PROD_CLONEDRIVE\0'; SCSITargetId = 0; Drive = 'K:' }
                [pscustomobject]@{ PNPDeviceID = 'SCSI\CDROM&VEN_ELBY&PROD_CLONEDRIVE\1'; SCSITargetId = 1; Drive = 'V:' }
            }
            function Invoke-FakeMountvol($letter, $action) {
                $global:LASTEXITCODE = 0
                if ($action -eq '/L') { if ($global:volumes[$letter]) { "    $($global:volumes[$letter])" } else { 'not found' }; return }
                if ($action -eq '/D') { $global:volumes.Remove($letter); return }
                if ($letter -eq 'Z:') { $global:blocked = $true }
                if ($letter -eq 'Y:') { return }
                if ($letter -eq 'X:' -or $global:blocked) { $global:LASTEXITCODE = 1; return }
                $global:volumes[$letter] = $action
            }
            """;
        var directory = Path.Combine(Path.GetTempPath(), "VnManager.Tests." + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var scriptPath = Path.Combine(directory, "script.ps1");
            var runPath = Path.Combine(directory, "run.ps1");
            File.WriteAllText(scriptPath, script.Replace(RealProgram, "$mountvol = 'Invoke-FakeMountvol'"));
            File.WriteAllText(runPath, fake + "\n& (Join-Path $PSScriptRoot 'script.ps1')\n" + """
                $code = $LASTEXITCODE
                $letters = $global:volumes.Keys | Sort-Object | ForEach-Object { "$($_[0])=$($global:volumes[$_] -replace '\D')" }
                "exit $code; $($letters -join ' ')"
                """);
            using var process = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{runPath}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true
            })!;
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return output.TrimEnd('\r', '\n');
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Nothing_to_assign_is_rejected() =>
        Assert.Throws<ArgumentException>(() => DriveLetterScript.Create(new Dictionary<int, char>()));
}
