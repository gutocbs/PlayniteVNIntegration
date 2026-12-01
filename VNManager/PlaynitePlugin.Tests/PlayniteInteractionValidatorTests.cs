using System;
using VNInstallation.Protocol.Contracts;
using VNInstallation.Protocol.Serialization;
using VnManager.PlaynitePlugin.Installation;

namespace VnManager.PlaynitePlugin.Tests;

public sealed class PlayniteInteractionValidatorTests
{
    [Fact]
    public void Nested_archive_selection_uses_an_all_files_picker_filter()
    {
        Assert.Equal("Todos os arquivos|*.*", NestedArchiveSelectionDialog.FileFilter);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Nested_archive_selection_without_an_initial_directory_is_rejected_before_accessing_Playnite(string? initialDirectory)
    {
        var request = new PlayniteInteractionRequest(
            ProtocolV1.SchemaVersion,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            @"K:\game.rar",
            "fingerprint",
            InteractionKind.SelectNestedArchive,
            "Caption",
            "Purpose",
            initialDirectory,
            "Archive files|*.rar",
            DateTimeOffset.UtcNow)
        {
            NestedArchiveSelection = new NestedArchiveSelectionPrompt(
                new[] { new NestedArchiveCandidatePrompt("game", "Game", new[] { "Game.rar" }) })
        };

        var result = new PlayniteInteractionValidator(null!, null!).Validate(request);

        Assert.False(result.CanHandle);
        Assert.Equal(ProtocolErrorCode.MissingRequiredField, result.ErrorCode);
    }
}
