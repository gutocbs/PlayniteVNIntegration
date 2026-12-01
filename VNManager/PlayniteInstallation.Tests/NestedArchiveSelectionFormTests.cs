using VNInstallation.Protocol.Contracts;
using VnManager.PlayniteInstallation.Domain;

namespace VnManager.PlayniteInstallation.Tests;

public sealed class NestedArchiveSelectionFormTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "NestedArchiveSelectionFormTests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void Continue_starts_disabled_and_a_multipart_member_selects_its_logical_candidate()
    {
        Directory.CreateDirectory(root);
        var member = CreateFile("Foo.part2.rar");
        var form = NestedArchiveSelectionForm.Create(Prompt(("foo", "Foo", new[] { "Foo.part1.rar", "Foo.part2.rar" })), root);

        Assert.False(form.CanContinue);
        Assert.True(form.TrySelect(member, out var candidate, out var validationError));
        Assert.Null(validationError);
        Assert.Equal("foo", candidate!.Id);
        Assert.Equal("Foo", form.SelectedCandidateName);
        Assert.Equal(Path.GetFullPath(member), form.SelectedPath);
        Assert.True(form.CanContinue);
    }

    [Fact]
    public void A_simple_rar_selects_its_candidate()
    {
        Directory.CreateDirectory(root);
        var member = CreateFile("Game.rar");
        var form = NestedArchiveSelectionForm.Create(Prompt(("game", "Game", new[] { "Game.rar" })), root);

        Assert.True(form.TrySelect(member, out var candidate, out _));

        Assert.Equal("game", candidate!.Id);
        Assert.Equal("Game", form.SelectedCandidateName);
    }

    [Theory]
    [InlineData("Game.zip")]
    [InlineData("Game.7z")]
    [InlineData("Game.z01")]
    [InlineData("Game.zip.001")]
    [InlineData("Game.7z.001")]
    public void An_offered_forwardable_member_selects_its_candidate(string memberName)
    {
        Directory.CreateDirectory(root);
        var member = CreateFile(memberName);
        var form = NestedArchiveSelectionForm.Create(Prompt(("game", "Game", new[] { memberName })), root);

        Assert.True(form.TrySelect(member, out var candidate, out var validationError));

        Assert.Null(validationError);
        Assert.Equal("game", candidate!.Id);
        Assert.Equal("Game", form.SelectedCandidateName);
    }

    [Theory]
    [InlineData("relative.rar")]
    [InlineData("\0")]
    public void Relative_or_malformed_paths_are_rejected(string selectedPath)
    {
        Directory.CreateDirectory(root);
        var form = NestedArchiveSelectionForm.Create(Prompt(("game", "Game", new[] { "Game.rar" })), root);

        Assert.False(form.TrySelect(selectedPath, out var candidate, out var validationError));

        Assert.Null(candidate);
        Assert.False(string.IsNullOrWhiteSpace(validationError));
        Assert.False(form.CanContinue);
    }

    [Fact]
    public void External_unoffered_and_missing_paths_are_rejected()
    {
        Directory.CreateDirectory(root);
        var offered = CreateFile("Game.rar");
        var unoffered = CreateFile("Other.rar");
        var outside = Path.Combine(Path.GetDirectoryName(root)!, "outside.rar");
        File.WriteAllText(outside, string.Empty);
        var form = NestedArchiveSelectionForm.Create(Prompt(("game", "Game", new[] { "Game.rar" })), root);

        foreach (var path in new[] { outside, unoffered, Path.Combine(root, "Missing.rar") })
        {
            Assert.False(form.TrySelect(path, out var candidate, out var validationError));
            Assert.Null(candidate);
            Assert.False(string.IsNullOrWhiteSpace(validationError));
        }

        Assert.True(form.TrySelect(offered, out _, out _));
    }

    [Fact]
    public void Reparse_point_member_is_rejected()
    {
        Directory.CreateDirectory(root);
        var target = Path.Combine(root, "Target.rar");
        File.WriteAllText(target, string.Empty);
        var link = Path.Combine(root, "Linked.rar");
        File.CreateSymbolicLink(link, target);
        var form = NestedArchiveSelectionForm.Create(Prompt(("linked", "Linked", new[] { "Linked.rar" })), root);

        Assert.False(form.TrySelect(link, out var candidate, out var validationError));

        Assert.Null(candidate);
        Assert.False(string.IsNullOrWhiteSpace(validationError));
    }

    [Fact]
    public void Intermediate_reparse_point_member_is_rejected()
    {
        Directory.CreateDirectory(root);
        var targetDirectory = Path.Combine(root, "Target");
        Directory.CreateDirectory(targetDirectory);
        File.WriteAllText(Path.Combine(targetDirectory, "Game.rar"), string.Empty);
        var linkedDirectory = Path.Combine(root, "Linked");
        Directory.CreateSymbolicLink(linkedDirectory, targetDirectory);
        var member = Path.Combine(linkedDirectory, "Game.rar");
        var form = NestedArchiveSelectionForm.Create(Prompt(("game", "Game", new[] { @"Linked\Game.rar" })), root);

        Assert.False(form.TrySelect(member, out var candidate, out var validationError));

        Assert.Null(candidate);
        Assert.False(string.IsNullOrWhiteSpace(validationError));
        Assert.False(form.CanContinue);
    }
    [Fact]
    public void Invalid_second_choice_preserves_the_prior_valid_selection()
    {
        Directory.CreateDirectory(root);
        var offered = CreateFile("Game.rar");
        var form = NestedArchiveSelectionForm.Create(Prompt(("game", "Game", new[] { "Game.rar" })), root);
        Assert.True(form.TrySelect(offered, out _, out _));

        Assert.False(form.TrySelect(Path.Combine(root, "Other.rar"), out _, out var validationError));

        Assert.False(string.IsNullOrWhiteSpace(validationError));
        Assert.Equal(Path.GetFullPath(offered), form.SelectedPath);
        Assert.Equal("Game", form.SelectedCandidateName);
        Assert.True(form.CanContinue);
    }

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }

    private string CreateFile(string relativePath)
    {
        var path = Path.Combine(root, relativePath);
        File.WriteAllText(path, string.Empty);
        return path;
    }

    private static NestedArchiveSelectionPrompt Prompt(params (string Id, string Name, string[] Members)[] candidates) =>
        new(candidates.Select(candidate => new NestedArchiveCandidatePrompt(candidate.Id, candidate.Name, candidate.Members)).ToArray());
}
