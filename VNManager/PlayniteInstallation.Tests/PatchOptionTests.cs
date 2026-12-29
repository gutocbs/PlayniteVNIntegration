using VNInstallation.Protocol.Contracts;
using VnManager.PlayniteInstallation.Domain;

namespace VnManager.PlayniteInstallation.Tests;

public sealed class PatchOptionTests
{
    private static readonly InstallationConfigurationSelection Selection = new(@"D:\Jogos\Game", @"D:\Jogos\Game\game.exe", null);

    [Fact]
    public void Create_lists_every_patch_unselected_and_explains_unavailable_ones()
    {
        var patches = PatchOption.Create(Prompt());

        Assert.Equal(new[] { "patch_foo.rar", "antigo.rar (protegido por senha)", "Extras/traducao.zip" }, patches.Select(patch => patch.Label));
        Assert.Equal(new[] { true, false, true }, patches.Select(patch => patch.IsAvailable));
        Assert.All(patches, patch => Assert.False(patch.IsSelected));
    }

    [Fact]
    public void Create_without_patches_returns_an_empty_list() =>
        Assert.Empty(PatchOption.Create(Prompt() with { PatchArchives = null }));

    [Fact]
    public void Apply_keeps_the_list_order_and_never_selects_an_unavailable_patch()
    {
        var patches = PatchOption.Create(Prompt());
        foreach (var patch in patches.Reverse()) patch.IsSelected = true;

        var selection = PatchOption.Apply(Selection, patches, openGameDirectory: true, openPatchesDirectory: true);

        Assert.Equal(new[] { "A", "C" }, selection.SelectedPatchIds);
        Assert.True(selection.OpenGameDirectory);
        Assert.True(selection.OpenPatchesDirectory);
        Assert.Equal(Selection.GameDirectory, selection.GameDirectory);
    }

    [Fact]
    public void Apply_without_patches_returns_the_same_selection() =>
        Assert.Same(Selection, PatchOption.Apply(Selection, Array.Empty<PatchOption>(), openGameDirectory: true, openPatchesDirectory: true));

    private static InstallationConfigurationPrompt Prompt() => new(InstallationFlowKind.Portable, null, null, Array.Empty<string>())
    {
        PatchArchives = new[]
        {
            new PatchArchivePrompt("A", "patch_foo.rar", null),
            new PatchArchivePrompt("B", "antigo.rar", PatchFailureKind.PasswordProtected),
            new PatchArchivePrompt("C", "Extras/traducao.zip", null)
        }
    };
}
