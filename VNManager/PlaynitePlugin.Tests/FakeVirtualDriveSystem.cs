using System;
using System.Collections.Generic;
using System.Linq;
using VnManager.PlayniteInstallation.VirtualDrives;

namespace VnManager.PlaynitePlugin.Tests;

/// <summary>Drives in memory; the tests never change the drives of the computer.</summary>
internal sealed class FakeVirtualDriveSystem : IVirtualDriveSystem
{
    public List<char?> Letters { get; set; } = ['K', 'V'];
    public char? Mounted { get; set; }
    public bool CanChangeCount { get; set; } = true;
    public Exception? ReadFailure { get; set; }
    public Exception? CountFailure { get; set; }
    public Exception? AssignFailure { get; set; }
    public List<string> Changes { get; } = [];

    public IReadOnlyList<VirtualDrive> GetDrives() => ReadFailure is null
        ? Letters.Select((letter, index) => new VirtualDrive(index, letter, letter is not null && letter == Mounted)).ToArray()
        : throw ReadFailure;

    public IReadOnlyCollection<char> GetUsedLetters() => [.. Letters.OfType<char>(), 'C'];

    public void SetCount(int count)
    {
        Changes.Add($"count {count}");
        if (CountFailure is not null) throw CountFailure;
        Letters = Letters.Take(count).ToList();
        while (Letters.Count < count) Letters.Add("LMNOP".First(letter => !Letters.Contains(letter)));
    }

    public void AssignLetters(IReadOnlyDictionary<int, char> letters)
    {
        Changes.Add("letters " + string.Join(",", letters.Select(letter => $"{letter.Key}={letter.Value}")));
        if (AssignFailure is not null) throw AssignFailure;
        foreach (var letter in letters) Letters[letter.Key] = letter.Value;
    }
}
