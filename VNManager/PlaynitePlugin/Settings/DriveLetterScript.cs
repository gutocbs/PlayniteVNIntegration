using System;
using System.Collections.Generic;
using System.Linq;

namespace VnManager.PlaynitePlugin.Settings;

/// <summary>
/// Windows PowerShell script that runs as administrator to change the letters of VirtualCloneDrive drives.
/// It only receives checked indexes and letters, and gives the original letters back when something fails.
/// </summary>
internal static class DriveLetterScript
{
    private const string Body = """
        $ErrorActionPreference = 'Stop'
        $mountvol = Join-Path ([Environment]::SystemDirectory) 'mountvol.exe'
        $moves = @(foreach ($index in $target.Keys) {
            $drive = Get-CimInstance Win32_CDROMDrive | Where-Object { $_.PNPDeviceID -like '*VEN_ELBY&PROD_CLONEDRIVE*' -and $_.SCSITargetId -eq $index }
            if (-not $drive -or $drive.Drive -notmatch '^[A-Z]:$') { exit 2 }
            $volume = "$(& $mountvol $drive.Drive /L)".Trim()
            if (-not $volume.StartsWith('\\?\Volume{')) { exit 2 }
            [pscustomobject]@{ Old = $drive.Drive; New = "$($target[$index]):"; Volume = $volume }
        })
        $assigned = @()
        try {
            foreach ($move in $moves) {
                & $mountvol $move.Old /D | Out-Null
                if ($LASTEXITCODE -ne 0) { throw 'remove' }
            }
            foreach ($move in $moves) {
                & $mountvol $move.New $move.Volume | Out-Null
                if ($LASTEXITCODE -ne 0) { throw 'assign' }
                $assigned += $move
            }
        }
        catch {
            $ErrorActionPreference = 'Continue'
            foreach ($move in $assigned) { & $mountvol $move.New /D | Out-Null }
            foreach ($move in $moves) { & $mountvol $move.Old $move.Volume | Out-Null }
            exit 1
        }
        exit 0
        """;

    public static string Create(IReadOnlyDictionary<int, char> letters)
    {
        if (letters is null) throw new ArgumentNullException(nameof(letters));
        if (letters.Count == 0 || letters.Any(letter => letter.Key is < 0 or >= VirtualDriveSettings.MaximumCount || letter.Value is < 'C' or > 'Z'))
        {
            throw new ArgumentException("Each drive index from 0 to 14 needs a letter from C to Z.", nameof(letters));
        }

        var target = string.Join("; ", letters.Select(letter => $"{letter.Key} = '{letter.Value}'"));
        return $"$target = @{{ {target} }}\n{Body}";
    }
}
