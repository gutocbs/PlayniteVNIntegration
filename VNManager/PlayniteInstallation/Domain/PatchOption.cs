using VNInstallation.Protocol.Contracts;

namespace VnManager.PlayniteInstallation.Domain;

/// <summary>A compressed file found with the game, shown as a checkbox in the final dialog.</summary>
public sealed class PatchOption
{
    private PatchOption(PatchArchivePrompt patch)
    {
        Id = patch.Id;
        IsAvailable = patch.UnavailableReason is null;
        Label = patch.UnavailableReason is { } reason
            ? $"{patch.DisplayName} ({PatchMessages.Reason(reason)})"
            : patch.DisplayName;
    }

    public string Id { get; }
    public string Label { get; }
    public bool IsAvailable { get; }
    public bool IsSelected { get; set; }

    public static IReadOnlyList<PatchOption> Create(InstallationConfigurationPrompt prompt)
    {
        if (prompt is null) throw new ArgumentNullException(nameof(prompt));

        return prompt.PatchArchives?.Select(patch => new PatchOption(patch)).ToArray() ?? Array.Empty<PatchOption>();
    }

    public static InstallationConfigurationSelection Apply(
        InstallationConfigurationSelection selection,
        IReadOnlyList<PatchOption> patches,
        bool openGameDirectory,
        bool openPatchesDirectory)
    {
        if (selection is null) throw new ArgumentNullException(nameof(selection));
        if (patches is null) throw new ArgumentNullException(nameof(patches));
        if (patches.Count == 0) return selection;

        return selection with
        {
            SelectedPatchIds = patches.Where(patch => patch.IsAvailable && patch.IsSelected).Select(patch => patch.Id).ToArray(),
            OpenGameDirectory = openGameDirectory,
            OpenPatchesDirectory = openPatchesDirectory
        };
    }
}
