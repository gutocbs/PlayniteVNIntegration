using System;
using System.Collections.Generic;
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

    [Fact]
    public void Nothing_to_assign_is_rejected() =>
        Assert.Throws<ArgumentException>(() => DriveLetterScript.Create(new Dictionary<int, char>()));
}
