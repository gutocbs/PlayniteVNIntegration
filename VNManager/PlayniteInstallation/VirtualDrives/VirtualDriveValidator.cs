namespace VnManager.PlayniteInstallation.VirtualDrives;

/// <summary>Checks a change of drives before anything happens; unchanged drives are always accepted.</summary>
public static class VirtualDriveValidator
{
    private const string Field = "Imagens de disco > Discos virtuais";

    public static bool HasChanges(IReadOnlyList<VirtualDrive> current, IReadOnlyList<char?> desired)
    {
        if (current is null) throw new ArgumentNullException(nameof(current));
        if (desired is null) throw new ArgumentNullException(nameof(desired));

        return current.Count != desired.Count
            || current.Where((drive, position) => desired[position] is { } letter && letter != drive.Letter).Any();
    }

    public static IReadOnlyList<string> Validate(
        IReadOnlyList<VirtualDrive> current,
        IReadOnlyList<char?> desired,
        IReadOnlyCollection<char> usedLetters,
        bool isInstallerRunning)
    {
        if (usedLetters is null) throw new ArgumentNullException(nameof(usedLetters));
        if (!HasChanges(current, desired)) return [];

        var errors = new List<string>();
        if (isInstallerRunning) errors.Add($"{Field}: conclua a instalação em andamento antes de mudar os discos.");
        errors.AddRange(current
            .Where(drive => drive.HasMedia)
            .Select(drive => $"{Field}: desmonte a imagem em {drive.Letter}: antes de mudar os discos."));

        var letters = desired.Where(letter => letter is not null).Select(letter => letter!.Value).ToArray();
        errors.AddRange(letters
            .GroupBy(letter => letter)
            .Where(group => group.Count() > 1)
            .Select(group => $"{Field}: a letra {group.Key}: foi escolhida para mais de um disco."));
        errors.AddRange(letters
            .Distinct()
            .Where(letter => usedLetters.Contains(letter) && current.All(drive => drive.Letter != letter))
            .Select(letter => $"{Field}: a letra {letter}: já está em uso."));
        return errors;
    }
}
