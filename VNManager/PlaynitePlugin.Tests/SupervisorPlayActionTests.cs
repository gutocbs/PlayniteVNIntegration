using System;
using System.Linq;
using Playnite.SDK.Models;
using VnManager.PlaynitePlugin.Launching;

namespace VnManager.PlaynitePlugin.Tests;

public sealed class SupervisorPlayActionTests
{
    [Fact]
    public void ToSingleLine_EscapesLineBreaksInGameNames()
    {
        var gameName = "First line\r\nSecond line";

        var value = SupervisorPlayAction.ToSingleLine(gameName);

        Assert.Equal("First line\\r\\nSecond line", value);
        Assert.DoesNotContain('\r', value);
        Assert.DoesNotContain('\n', value);
    }

    [Fact]
    public void BuildDiagnosticMessage_UsesOnlySafeSingleLineFields()
    {
        const string gameName = "Game\r\n秘密";
        const string launcherName = "Locale\nEmulator";
        const string executable = @"C:\\supervisor-canary\\nested\\game.exe";
        const string arguments = "--argument-canary=秘密";
        var gameId = Guid.Parse("8c9f3567-d9b8-4bcb-8900-6458b9a08ba4");

        var message = SupervisorPlayAction.BuildDiagnosticMessage(
            gameId,
            gameName,
            launcherName,
            executable,
            arguments);

        Assert.Contains("Game\\r\\n秘密", message);
        Assert.Contains(gameId.ToString(), message);
        Assert.Contains("Locale\\nEmulator", message);
        Assert.Contains("game.exe", message);
        Assert.Contains("ArgumentsPresent=True", message);
        Assert.DoesNotContain("supervisor-canary", message);
        Assert.DoesNotContain("nested", message);
        Assert.DoesNotContain(arguments, message);
    }

    [Fact]
    public void BuildDiagnosticMessage_ReportsMissingArgumentsWithoutLoggingThem()
    {
        var message = SupervisorPlayAction.BuildDiagnosticMessage(
            Guid.Parse("8c9f3567-d9b8-4bcb-8900-6458b9a08ba4"),
            "Game",
            "NoRegionLoader",
            @"C:\\games\\game.exe",
            "   ");

        Assert.Contains("ArgumentsPresent=False", message);
    }

    [Fact]
    public void FindLauncherName_ReturnsNull_When_NoLauncherFeature()
    {
        Assert.Null(SupervisorPlayAction.FindLauncherName(new[] { "Action", "Visual Novel" }));
    }

    [Fact]
    public void FindLauncherName_TrimsNameAfterPrefix()
    {
        Assert.Equal(
            "Locale Emulator",
            SupervisorPlayAction.FindLauncherName(new[] { "Other", "[launcher]  Locale Emulator " }));
    }

    [Fact]
    public void FindLauncherName_KeepsEmptyName_When_PrefixHasNoName()
    {
        Assert.Equal(string.Empty, SupervisorPlayAction.FindLauncherName(new[] { "[Launcher]" }));
    }

    [Fact]
    public void FindFileAction_SkipsNonFileAndEmptyPathActions()
    {
        var expected = new GameAction { Type = GameActionType.File, Path = @"C:\G\g.exe" };
        var actions = new[]
        {
            new GameAction { Type = GameActionType.Script, Path = @"C:\s.ps1" },
            new GameAction { Type = GameActionType.File, Path = "" },
            expected
        };

        Assert.Same(expected, SupervisorPlayAction.FindFileAction(actions));
    }

    [Fact]
    public void BuildArguments_AppendsOriginalArgumentsAfterSeparator()
    {
        Assert.Equal(
            "--executable \"C:\\G\\g.exe\" --launcher \"NoRegionLoader\" -- -w 1",
            SupervisorPlayAction.BuildArguments(@"C:\G\g.exe", "NoRegionLoader", "-w 1"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BuildArguments_OmitsSeparator_When_NoOriginalArguments(string? original)
    {
        Assert.Equal(
            "--executable \"C:\\G\\g.exe\" --launcher \"Locale Emulator\"",
            SupervisorPlayAction.BuildArguments(@"C:\G\g.exe", "Locale Emulator", original));
    }
}
