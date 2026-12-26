using System.Globalization;

namespace VnManager.PlayniteInstallation.Configuration;

/// <summary>Checks what the user edited; each message names the tab and the field to correct.</summary>
public static class PluginConfigurationValidator
{
    public static IReadOnlyList<string> Validate(
        ConfigurationSnapshot original,
        PluginConfigurationValues edited,
        Func<string, bool> fileExists,
        Func<bool> isInstallerRunning)
    {
        if (original is null) throw new ArgumentNullException(nameof(original));
        if (edited is null) throw new ArgumentNullException(nameof(edited));
        if (fileExists is null) throw new ArgumentNullException(nameof(fileExists));
        if (isInstallerRunning is null) throw new ArgumentNullException(nameof(isInstallerRunning));

        var errors = new List<string>();
        AddFolderErrors(original, edited, isInstallerRunning, errors);
        AddDiskImageErrors(original.Values, edited, fileExists, errors);
        AddLauncherErrors(original.Values, edited, fileExists, errors);
        AddProcessErrors(edited, errors);
        AddLogErrors(edited, errors);
        return errors;
    }

    private static void AddFolderErrors(
        ConfigurationSnapshot original,
        PluginConfigurationValues edited,
        Func<bool> isInstallerRunning,
        List<string> errors)
    {
        var values = original.Values;
        var hasNoSavedFolders = original.MissingFiles.Contains(ConfigurationFiles.Settings)
            || original.InvalidFiles.Contains(ConfigurationFiles.Settings);
        if (hasNoSavedFolders && string.IsNullOrWhiteSpace(edited.StagingRoot) && string.IsNullOrWhiteSpace(edited.PortableLibraryRoot))
        {
            // The installer cannot run without folders, so a file with only the log limit would be useless.
            if (edited.InstallerLogDays != values.InstallerLogDays) errors.Add("Logs > Instalação: configure as pastas da instalação primeiro.");
            return;
        }

        AddFolderError("Extração temporária", edited.StagingRoot, errors);
        AddFolderError("Jogos portáteis", edited.PortableLibraryRoot, errors);
        var hasChanged = edited.StagingRoot != values.StagingRoot || edited.PortableLibraryRoot != values.PortableLibraryRoot;
        if (hasChanged && isInstallerRunning())
        {
            errors.Add("Instalação > Pastas: conclua a instalação em andamento antes de trocar as pastas.");
        }
    }

    private static void AddFolderError(string field, string path, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            errors.Add($"Instalação > {field}: informe uma pasta.");
        }
        else if (!IsFullPath(path.Trim()))
        {
            errors.Add($"Instalação > {field}: informe um caminho completo.");
        }
    }

    private static void AddDiskImageErrors(PluginConfigurationValues original, PluginConfigurationValues edited, Func<string, bool> fileExists, List<string> errors)
    {
        var otherFieldChanged = edited.MountTimeoutSeconds != original.MountTimeoutSeconds
            || edited.AutoPlayWindowSeconds != original.AutoPlayWindowSeconds;
        AddExecutableError("Imagens de disco > VirtualCloneDrive", original.VirtualCloneDriveExecutable, edited.VirtualCloneDriveExecutable, otherFieldChanged, fileExists, errors);
        AddPositiveNumberError("Imagens de disco > Tempo máximo para montar", edited.MountTimeoutSeconds, errors);
        AddPositiveNumberError("Imagens de disco > Espera pela reprodução automática", edited.AutoPlayWindowSeconds, errors);
    }

    private static void AddLauncherErrors(PluginConfigurationValues original, PluginConfigurationValues edited, Func<string, bool> fileExists, List<string> errors)
    {
        var profileChanged = edited.LocaleEmulatorProfileId != original.LocaleEmulatorProfileId;
        var localeEmulatorChanged = edited.LocaleEmulatorExecutable != original.LocaleEmulatorExecutable;
        AddExecutableError("Launchers > Locale Emulator", original.LocaleEmulatorExecutable, edited.LocaleEmulatorExecutable, profileChanged, fileExists, errors);
        if ((profileChanged || localeEmulatorChanged) && string.IsNullOrWhiteSpace(edited.LocaleEmulatorProfileId))
        {
            errors.Add("Launchers > Perfil: escolha um perfil.");
        }

        AddExecutableError("Launchers > NoRegionLoader", original.NoRegionLoaderExecutable, edited.NoRegionLoaderExecutable, otherFieldChanged: false, fileExists, errors);
    }

    // A saved path is not checked again: the program may be uninstalled, and that must not block other changes.
    private static void AddExecutableError(
        string field,
        string original,
        string edited,
        bool otherFieldChanged,
        Func<string, bool> fileExists,
        List<string> errors)
    {
        var hasChanged = edited != original;
        if (string.IsNullOrWhiteSpace(edited))
        {
            if (hasChanged || otherFieldChanged) errors.Add($"{field}: informe o executável.");
        }
        else if (hasChanged && !fileExists(edited.Trim()))
        {
            errors.Add($"{field}: o arquivo não existe.");
        }
    }

    private static void AddProcessErrors(PluginConfigurationValues edited, List<string> errors)
    {
        AddPositiveNumberError("Processos > Tempo máximo para o jogo abrir", edited.GameStartTimeoutSeconds, errors);
        if (!TryParseNumber(edited.MonitorWindowSeconds, out _))
        {
            errors.Add("Processos > Espera pelos processos monitorados: informe zero ou um número inteiro maior.");
        }

        foreach (var rule in edited.ExecutableRules)
        {
            if (string.IsNullOrWhiteSpace(rule.Name))
            {
                errors.Add("Processos > Regras por executável: informe o nome do executável.");
            }
            else if (!string.IsNullOrWhiteSpace(rule.TimeoutSeconds) && !IsPositiveNumber(rule.TimeoutSeconds))
            {
                errors.Add($"Processos > Regras por executável: o tempo de {rule.Name.Trim()} deve ser um número inteiro maior que zero.");
            }
        }
    }

    private static void AddLogErrors(PluginConfigurationValues edited, List<string> errors)
    {
        AddLogDaysError("Execução dos jogos", edited.LauncherLogDays, errors);
        AddLogDaysError("Instalação", edited.InstallerLogDays, errors);
    }

    private static void AddLogDaysError(string field, string text, List<string> errors)
    {
        if (!TryParseNumber(text, out var days) || days is < 1 or > 365)
        {
            errors.Add($"Logs > {field}: informe um número de 1 a 365.");
        }
    }

    private static void AddPositiveNumberError(string field, string text, List<string> errors)
    {
        if (!IsPositiveNumber(text)) errors.Add($"{field}: informe um número inteiro maior que zero.");
    }

    private static bool IsPositiveNumber(string text) => TryParseNumber(text, out var number) && number > 0;

    private static bool TryParseNumber(string text, out int number) =>
        int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out number);

    // Path.IsPathFullyQualified is not available in .NET Standard 2.0.
    private static bool IsFullPath(string path)
    {
        if (path.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || path.IndexOfAny(['|', '<', '>', '"', '*', '?']) >= 0) return false;
        var hasDrive = path.Length >= 3 && char.IsLetter(path[0]) && path[1] == ':' && IsSeparator(path[2]);
        var isShare = path.Length >= 3 && IsSeparator(path[0]) && IsSeparator(path[1]);
        return hasDrive || isShare;
    }

    private static bool IsSeparator(char character) => character is '\\' or '/';
}
