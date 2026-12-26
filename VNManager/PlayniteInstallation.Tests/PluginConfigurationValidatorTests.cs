using VnManager.PlayniteInstallation.Configuration;

namespace VnManager.PlayniteInstallation.Tests;

public sealed class PluginConfigurationValidatorTests
{
    private const string PositiveNumber = "informe um número inteiro maior que zero.";
    private const string InstallerRunning = "Instalação > Pastas: conclua a instalação em andamento antes de trocar as pastas.";

    public static TheoryData<string, Action<PluginConfigurationValues>, string> InvalidEdits => new()
    {
        { "relative staging", values => values.StagingRoot = @"Temp\x", "Instalação > Extração temporária: informe um caminho completo." },
        { "drive without separator", values => values.StagingRoot = "K:Temp", "Instalação > Extração temporária: informe um caminho completo." },
        { "invalid character", values => values.StagingRoot = "K:\\a|b", "Instalação > Extração temporária: informe um caminho completo." },
        { "relative portable", values => values.PortableLibraryRoot = @"\Games", "Instalação > Jogos portáteis: informe um caminho completo." },
        { "blank staging", values => values.StagingRoot = " ", "Instalação > Extração temporária: informe uma pasta." },
        { "blank portable", values => values.PortableLibraryRoot = "", "Instalação > Jogos portáteis: informe uma pasta." },
        { "missing disk tool", values => values.VirtualCloneDriveExecutable = @"C:\missing.exe", "Imagens de disco > VirtualCloneDrive: o arquivo não existe." },
        { "missing locale tool", values => values.LocaleEmulatorExecutable = @"C:\missing.exe", "Launchers > Locale Emulator: o arquivo não existe." },
        { "missing region tool", values => values.NoRegionLoaderExecutable = @"C:\missing.exe", "Launchers > NoRegionLoader: o arquivo não existe." },
        { "blank disk tool", values => values.VirtualCloneDriveExecutable = "", "Imagens de disco > VirtualCloneDrive: informe o executável." },
        { "blank locale tool", values => values.LocaleEmulatorExecutable = "", "Launchers > Locale Emulator: informe o executável." },
        { "blank region tool", values => values.NoRegionLoaderExecutable = "", "Launchers > NoRegionLoader: informe o executável." },
        { "blank profile", values => values.LocaleEmulatorProfileId = "", "Launchers > Perfil: escolha um perfil." },
        { "zero start time", values => values.GameStartTimeoutSeconds = "0", "Processos > Tempo máximo para o jogo abrir: " + PositiveNumber },
        { "text start time", values => values.GameStartTimeoutSeconds = "abc", "Processos > Tempo máximo para o jogo abrir: " + PositiveNumber },
        { "decimal start time", values => values.GameStartTimeoutSeconds = "2,5", "Processos > Tempo máximo para o jogo abrir: " + PositiveNumber },
        { "blank mount time", values => values.MountTimeoutSeconds = "", "Imagens de disco > Tempo máximo para montar: " + PositiveNumber },
        { "zero autoplay time", values => values.AutoPlayWindowSeconds = "0", "Imagens de disco > Espera pela reprodução automática: " + PositiveNumber },
        { "negative monitor time", values => values.MonitorWindowSeconds = "-1", "Processos > Espera pelos processos monitorados: informe zero ou um número inteiro maior." },
        { "launcher logs", values => values.LauncherLogDays = "0", "Logs > Execução dos jogos: informe um número de 1 a 365." },
        { "installer logs", values => values.InstallerLogDays = "366", "Logs > Instalação: informe um número de 1 a 365." },
        { "nameless rule", values => values.ExecutableRules.Add(new ExecutableRuleValues()), "Processos > Regras por executável: informe o nome do executável." },
        { "rule time", values => values.ExecutableRules.Add(new ExecutableRuleValues { Name = "rugp.exe", TimeoutSeconds = "x" }), "Processos > Regras por executável: o tempo de rugp.exe deve ser um número inteiro maior que zero." }
    };

    [Theory]
    [MemberData(nameof(InvalidEdits), DisableDiscoveryEnumeration = true)]
    public void Invalid_edit_has_one_message(string scenario, Action<PluginConfigurationValues> edit, string expected)
    {
        Assert.NotEmpty(scenario);
        Assert.Equal([expected], Validate(Configured(), edit));
    }

    [Fact]
    public void Valid_edits_are_accepted() => Assert.Empty(Validate(Configured(), values =>
    {
        values.StagingRoot = @"\\server\share\staging";
        values.PortableLibraryRoot = "L:/Games";
        values.VirtualCloneDriveExecutable = @"C:\exists.exe";
        values.MonitorWindowSeconds = "0";
        values.LauncherLogDays = "365";
        values.InstallerLogDays = " 1 ";
        values.ExecutableRules.Add(new ExecutableRuleValues { Name = "rugp.exe" });
    }));

    [Fact]
    public void Folders_cannot_change_while_the_installer_runs() =>
        Assert.Equal([InstallerRunning], Validate(Configured(), values => values.StagingRoot = @"L:\New", installerRunning: true));

    [Fact]
    public void Installer_running_allows_other_changes() =>
        Assert.Empty(Validate(Configured(), values => values.GameStartTimeoutSeconds = "90", installerRunning: true));

    [Fact]
    public void Unchanged_missing_program_does_not_block_other_changes() =>
        Assert.Empty(Validate(Configured(), values => values.LauncherLogDays = "20"));

    [Fact]
    public void Both_folders_can_stay_empty_before_first_setup() =>
        Assert.Empty(Validate(NotConfigured(), values => values.LauncherLogDays = "20"));

    [Fact]
    public void Unreadable_settings_do_not_block_other_changes() =>
        Assert.Empty(Validate(
            NotConfigured() with { MissingFiles = [], InvalidFiles = [ConfigurationFiles.Settings] },
            values => values.LauncherLogDays = "20"));

    [Fact]
    public void One_folder_requires_the_other() =>
        Assert.Equal(["Instalação > Jogos portáteis: informe uma pasta."], Validate(NotConfigured(), values => values.StagingRoot = @"K:\Staging"));

    [Fact]
    public void Installer_logs_need_the_folders() =>
        Assert.Equal(
            ["Logs > Instalação: configure as pastas da instalação primeiro."],
            Validate(NotConfigured(), values => values.InstallerLogDays = "20"));

    [Fact]
    public void Disk_times_need_the_program() =>
        Assert.Equal(
            ["Imagens de disco > VirtualCloneDrive: informe o executável."],
            Validate(NotConfigured(), values => values.MountTimeoutSeconds = "20"));

    [Fact]
    public void Profile_needs_the_program() =>
        Assert.Equal(
            ["Launchers > Locale Emulator: informe o executável."],
            Validate(NotConfigured(), values => values.LocaleEmulatorProfileId = "profile"));

    private static IReadOnlyList<string> Validate(ConfigurationSnapshot original, Action<PluginConfigurationValues> edit, bool installerRunning = false)
    {
        var edited = original.Values.Clone();
        edit(edited);
        return PluginConfigurationValidator.Validate(original, edited, path => path == @"C:\exists.exe", () => installerRunning);
    }

    // The configured programs do not exist, as when a tool was uninstalled.
    private static ConfigurationSnapshot Configured() => new(
        new PluginConfigurationValues
        {
            StagingRoot = @"K:\Staging",
            PortableLibraryRoot = @"K:\Games",
            VirtualCloneDriveExecutable = @"C:\uninstalled.exe",
            LocaleEmulatorExecutable = @"C:\uninstalled.exe",
            LocaleEmulatorProfileId = "profile",
            NoRegionLoaderExecutable = @"C:\uninstalled.exe"
        },
        [],
        []);

    private static ConfigurationSnapshot NotConfigured() => new(
        new PluginConfigurationValues(),
        [ConfigurationFiles.Settings, ConfigurationFiles.DiskImage, ConfigurationFiles.LocaleEmulator, ConfigurationFiles.NoRegionLoader],
        []);
}
