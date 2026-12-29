using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Playnite.SDK;
using VNInstallation.Protocol.Contracts;
using VNInstallation.Protocol.Serialization;
using VnManager.PlaynitePlugin.Installation;

namespace VnManager.PlaynitePlugin.Tests;

public sealed class InstalledResultFollowUpTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "VnManagerFollowUp", Guid.NewGuid().ToString("N"));
    private readonly string game;
    private readonly List<string> opened = new();
    private readonly List<(string Id, string Text)> notifications = new();

    public InstalledResultFollowUpTests()
    {
        game = Path.Combine(root, "Jogo");
        Directory.CreateDirectory(Path.Combine(game, "Patches"));
        Directory.CreateDirectory(Path.Combine(root, "Jogo2"));
    }

    [Fact]
    public void Opens_the_game_folder_and_folders_beneath_it()
    {
        var patches = Path.Combine(game, "Patches");

        Run(Result() with { DirectoriesToOpen = new[] { game, patches } });

        Assert.Equal(new[] { game, patches }, opened);
        Assert.Empty(notifications);
    }

    [Fact]
    public void Refuses_folders_outside_the_game()
    {
        Run(Result() with { DirectoriesToOpen = new[] { Path.Combine(root, "Jogo2"), Path.Combine(game, "..", "Jogo2"), "Patches", root } });

        Assert.Empty(opened);
        Assert.Equal(4, notifications.Count);
        Assert.Equal(4, notifications.Select(notification => notification.Id).Distinct().Count());
    }

    [Fact]
    public void Missing_or_failing_folder_becomes_a_notification()
    {
        var missing = Path.Combine(game, "Ausente");
        var patches = Path.Combine(game, "Patches");
        var result = Result() with
        {
            DirectoriesToOpen = new[] { missing, game, patches },
            PatchFailures = new[] { new PatchFailure("patch_foo.rar", PatchFailureKind.KeepFailed, null) }
        };

        Run(result, directory =>
        {
            if (directory == game) throw new InvalidOperationException("explorer failed");
            opened.Add(directory);
        });

        Assert.Equal(new[] { patches }, opened);
        Assert.Contains(notifications, notification => notification.Text == $"A pasta {missing} não pôde ser aberta.");
        Assert.Contains(notifications, notification => notification.Text == $"A pasta {game} não pôde ser aberta.");
        Assert.Equal(3, notifications.Count);
    }

    [Fact]
    public void Each_failure_has_its_own_notification()
    {
        var result = Result() with
        {
            PatchFailures = new[]
            {
                new PatchFailure("um.rar", PatchFailureKind.PasswordProtected, null),
                new PatchFailure("dois.rar", PatchFailureKind.Unreadable, null)
            }
        };

        Run(result);

        Assert.Equal(new[] { $"VNOrchestrator-patch-{result.RequestId}-0", $"VNOrchestrator-patch-{result.RequestId}-1" }, notifications.Select(notification => notification.Id));
        Assert.Equal("Foo foi instalado, mas o patch um.rar não foi aplicado: o arquivo tem senha.", notifications[0].Text);
    }

    [Fact]
    public void Result_without_patch_fields_does_nothing()
    {
        Run(Result());

        Assert.Empty(opened);
        Assert.Empty(notifications);
    }

    public void Dispose() => Directory.Delete(root, recursive: true);

    private void Run(InstalledGameResult result, Action<string>? open = null) =>
        new InstalledResultFollowUp((id, text) => notifications.Add((id, text)), open ?? opened.Add, LogManager.GetLogger()).Run("Foo", result);

    private InstalledGameResult Result() => new(
        ProtocolV1.SchemaVersion, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Path.Combine(root, "Foo.zip"), "fingerprint",
        game, Path.Combine(game, "Foo.exe"), game, DateTimeOffset.UtcNow);
}
