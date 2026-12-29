using System;
using System.IO;
using System.Linq;

namespace VnManager.PlaynitePlugin.Tests;

public sealed class VnManagerSettingsTests : IDisposable
{
    private readonly SettingsFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void BeginEdit_loads_current_values()
    {
        _fixture.Settings.BeginEdit();
        Assert.Equal(@"K:\Staging", _fixture.Settings.Values.StagingRoot);
        Assert.Null(_fixture.Settings.LoadWarning);

        _fixture.Write("settings.json", """{"StagingRoot":"L:\\New","PortableLibraryRoot":"K:\\Games"}""");
        _fixture.Settings.BeginEdit();

        Assert.Equal(@"L:\New", _fixture.Settings.Values.StagingRoot);
    }

    [Fact]
    public void CancelEdit_writes_nothing()
    {
        var before = _fixture.Read("settings.json");
        _fixture.Settings.BeginEdit();
        _fixture.Settings.Values.StagingRoot = @"L:\New";

        _fixture.Settings.CancelEdit();

        Assert.Equal(before, _fixture.Read("settings.json"));
        Assert.Equal(@"K:\Staging", _fixture.Settings.Values.StagingRoot);
    }

    [Fact]
    public void VerifySettings_returns_validation_errors_and_writes_nothing()
    {
        var before = _fixture.Read("settings.json");
        _fixture.Settings.BeginEdit();
        _fixture.Settings.Values.StagingRoot = "relative";

        Assert.False(_fixture.Settings.VerifySettings(out var errors));

        Assert.Equal(["Instalação > Extração temporária: informe um caminho completo."], errors);
        Assert.Equal(before, _fixture.Read("settings.json"));
    }

    [Fact]
    public void EndEdit_saves_changes()
    {
        _fixture.Settings.BeginEdit();
        _fixture.Settings.Values.StagingRoot = @"L:\New";

        Assert.True(_fixture.Settings.VerifySettings(out _));
        _fixture.Settings.EndEdit();

        Assert.Contains(@"L:\\New", _fixture.Read("settings.json"));
        Assert.Empty(_fixture.Prompts.FailedFiles);
    }

    [Fact]
    public void EndEdit_reports_files_that_failed()
    {
        File.SetAttributes(_fixture.PathOf("settings.json"), FileAttributes.ReadOnly);
        _fixture.Settings.BeginEdit();
        _fixture.Settings.Values.StagingRoot = @"L:\New";

        _fixture.Settings.EndEdit();

        Assert.Equal(["settings.json"], _fixture.Prompts.FailedFiles);
    }

    [Fact]
    public void Invalid_file_sets_the_warning()
    {
        _fixture.Write("disk-image.json", "{ broken");

        _fixture.Settings.BeginEdit();

        Assert.Equal("Não foi possível ler disk-image.json. Os campos mostram os valores padrão.", _fixture.Settings.LoadWarning);
    }

    [Fact]
    public void Invalid_file_is_replaced_only_after_confirmation()
    {
        _fixture.Write("logging.json", "{ broken");
        _fixture.Settings.BeginEdit();
        _fixture.Settings.Values.LauncherLogDays = "20";

        _fixture.Settings.EndEdit();
        Assert.Equal("{ broken", _fixture.Read("logging.json"));

        _fixture.Prompts.ReplaceInvalidFiles = true;
        _fixture.Settings.EndEdit();

        Assert.Equal(["logging.json", "logging.json"], _fixture.Prompts.ConfirmedFiles);
        Assert.Contains("20", _fixture.Read("logging.json"));
    }

    [Fact]
    public void Changing_the_executable_reloads_profiles()
    {
        _fixture.Settings.BeginEdit();
        Assert.Equal(["Japanese", "Japanese (Admin)"], _fixture.Settings.Profiles.Select(profile => profile.Name));

        _fixture.Settings.Values.LocaleEmulatorExecutable = @"C:\nowhere\LEProc.exe";

        Assert.Empty(_fixture.Settings.Profiles);
        Assert.Equal("id-2", _fixture.Settings.Values.LocaleEmulatorProfileId);
    }

    [Fact]
    public void Saved_profile_missing_from_the_list_is_kept()
    {
        _fixture.Write("locale-emulator.json", _fixture.Read("locale-emulator.json").Replace("id-2", "removed"));

        _fixture.Settings.BeginEdit();

        var profile = _fixture.Settings.Profiles.Last();
        Assert.Equal(("removed", "removed"), (profile.Id, profile.Name));
        Assert.Equal("removed", _fixture.Settings.Values.LocaleEmulatorProfileId);
    }

    [Fact]
    public void Saving_another_tab_does_not_touch_the_drives()
    {
        ConfigureDisk();
        _fixture.InstallerRunning = true;
        _fixture.Drives.Mounted = 'K';
        _fixture.Settings.BeginEdit();
        _fixture.Settings.Values.MountTimeoutSeconds = "50";

        Save();

        Assert.Empty(_fixture.Drives.Changes);
        Assert.Contains("00:00:50", _fixture.Read("disk-image.json"));
        Assert.DoesNotContain("VirtualDrive", _fixture.Read("disk-image.json"));
    }

    [Fact]
    public void Saving_drives_writes_the_resulting_letters()
    {
        ConfigureDisk();
        _fixture.Settings.BeginEdit();
        _fixture.Settings.Drives.Count = 3;
        _fixture.Settings.Drives.Rows[1].Letter = 'X';

        Save();

        Assert.Equal(["count 3", "letters 1=X"], _fixture.Drives.Changes);
        Assert.Equal(['K', 'X', 'L'], SavedLetters());
        Assert.Empty(_fixture.Prompts.DriveMessages);

        _fixture.Settings.EndEdit();
        Assert.Equal(2, _fixture.Drives.Changes.Count);
    }

    [Fact]
    public void Automatic_choice_is_kept_after_saving_and_can_be_chosen_again()
    {
        ConfigureDisk();
        _fixture.Settings.BeginEdit();
        _fixture.Settings.Drives.Count = 3;
        Save();

        _fixture.Settings.BeginEdit();
        Assert.Equal(["K:", "V:", "Automática (L:)"], SelectedDrives());
        _fixture.Settings.Drives.Rows[2].Letter = 'X';
        Save();

        _fixture.Settings.BeginEdit();
        Assert.Equal(["K:", "V:", "X:"], SelectedDrives());
        _fixture.Drives.Changes.Clear();
        _fixture.InstallerRunning = true;
        _fixture.Settings.Drives.Rows[2].Letter = null;
        Save();

        _fixture.Settings.BeginEdit();
        Assert.Equal(["K:", "V:", "Automática (X:)"], SelectedDrives());
        Assert.Empty(_fixture.Drives.Changes);
        Assert.Equal(['K', 'V', 'X'], SavedLetters());
    }

    [Fact]
    public void Failed_count_keeps_the_saved_automatic_choice()
    {
        ConfigureDisk("""["K","V"], "AutomaticVirtualDrives": [1]""");
        _fixture.Drives.CountFailure = new InvalidOperationException();
        _fixture.Settings.BeginEdit();
        _fixture.Settings.Drives.Count = 3;

        Save();

        _fixture.Settings.BeginEdit();
        Assert.Equal(["K:", "Automática (V:)"], SelectedDrives());
        Assert.Equal([1], _fixture.Settings.Values.AutomaticVirtualDrives!);
    }

    [Fact]
    public void Saving_adopts_drives_changed_outside_playnite()
    {
        ConfigureDisk("""["K"]""");
        _fixture.InstallerRunning = true;
        _fixture.Settings.BeginEdit();

        Save();

        Assert.Empty(_fixture.Drives.Changes);
        Assert.Equal(['K', 'V'], SavedLetters());
    }

    [Fact]
    public void Cancelling_changes_no_drive()
    {
        ConfigureDisk();
        _fixture.Settings.BeginEdit();
        _fixture.Settings.Drives.Count = 5;

        _fixture.Settings.CancelEdit();

        Assert.Equal(2, _fixture.Settings.Drives.Count);
        Assert.Empty(_fixture.Drives.Changes);
    }

    [Fact]
    public void Drive_errors_block_every_change()
    {
        ConfigureDisk();
        _fixture.Settings.BeginEdit();
        _fixture.Settings.Drives.Count = 1;
        _fixture.Drives.Mounted = 'K';

        Assert.False(_fixture.Settings.VerifySettings(out var errors));

        Assert.Equal(["Imagens de disco > Discos virtuais: desmonte a imagem em K: antes de mudar os discos."], errors);
        Assert.Empty(_fixture.Drives.Changes);
    }

    [Fact]
    public void Changing_drives_needs_the_program()
    {
        _fixture.Settings.BeginEdit();
        _fixture.Settings.Drives.Count = 1;

        Assert.False(_fixture.Settings.VerifySettings(out var errors));

        Assert.Equal(["Imagens de disco > VirtualCloneDrive: informe o executável."], errors);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Failed_count_keeps_saved_letters_and_offers_the_program(bool opens)
    {
        ConfigureDisk("""["K","V"]""");
        _fixture.Drives.CountFailure = new InvalidOperationException();
        _fixture.Prompts.OpenDriveProgram = opens;
        _fixture.Settings.BeginEdit();
        _fixture.Settings.Drives.Count = 3;
        _fixture.Settings.Values.MountTimeoutSeconds = "50";

        Save();

        Assert.Equal(['K', 'V'], SavedLetters());
        Assert.Contains("00:00:50", _fixture.Read("disk-image.json"));
        Assert.Equal(["Não foi possível mudar a quantidade de discos. Abrir o VirtualCloneDrive para mudar por lá?"], _fixture.Prompts.DriveMessages);
        Assert.Equal(opens ? [_fixture.PathOf("VCDPrefs.exe")] : [], _fixture.Prompts.OpenedPrograms);
    }

    [Fact]
    public void Unchanged_letters_are_reported()
    {
        ConfigureDisk();
        _fixture.Drives.Letters = ['K', 'L'];
        _fixture.Drives.AssignFailure = new OperationCanceledException();
        _fixture.Settings.BeginEdit();
        _fixture.Settings.Drives.Rows[1].Letter = 'X';

        Save();

        Assert.Equal(['K', 'L'], SavedLetters());
        Assert.Equal(["Algumas letras não mudaram:\nDisco 2 continua em L:."], _fixture.Prompts.DriveMessages);
    }

    [Fact]
    public void Drive_without_a_letter_is_reported_with_a_solution()
    {
        ConfigureDisk();
        _fixture.Drives.Letters = ['K', null];
        _fixture.Settings.BeginEdit();
        _fixture.Settings.Drives.Rows[0].Letter = 'X';

        Save();

        Assert.Equal(['X'], SavedLetters());
        Assert.Equal(["Algumas letras não mudaram:\nDisco 2 está sem letra e não será usado. Atribua uma letra no Gerenciamento de Disco do Windows."], _fixture.Prompts.DriveMessages);
    }

    private void ConfigureDisk(string? letters = null)
    {
        _fixture.Write("VCDPrefs.exe", "");
        var executable = _fixture.PathOf("VCDMount.exe").Replace(@"\", @"\\");
        var property = letters is null ? "" : $", \"VirtualDriveLetters\": {letters}";
        _fixture.Write("disk-image.json", $$"""{"VirtualCloneDriveExecutable":"{{executable}}","MountReadinessTimeout":"00:00:30","AutoPlayObservationWindow":"00:00:03","ReadinessPollInterval":"00:00:00.250"{{property}}}""");
    }

    private void Save()
    {
        Assert.True(_fixture.Settings.VerifySettings(out var errors), string.Join("\n", errors));
        _fixture.Settings.EndEdit();
    }

    private string[] SelectedDrives() => _fixture.Settings.Drives.Rows.Select(row => row.Selected.Name).ToArray();

    private char[] SavedLetters()
    {
        _fixture.Settings.BeginEdit();
        return _fixture.Settings.Values.VirtualDriveLetters!.ToArray();
    }
}
