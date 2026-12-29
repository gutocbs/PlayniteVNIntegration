using System;
using System.IO;
using VnManager.PlayniteInstallation.Importing;
using VnManager.PlaynitePlugin.Importing;
using VnManager.PlaynitePlugin.Settings;

namespace VnManager.PlaynitePlugin.Tests;

public sealed class AutomaticImportSettingsTests : IDisposable
{
    private readonly SettingsFixture _fixture = new();
    private int _saves;

    public AutomaticImportSettingsTests() => _fixture.SaveUserSettings = _ => _saves++;

    public void Dispose() => _fixture.Dispose();

    private AutomaticImportSettings Import => _fixture.Settings.AutomaticImport;

    [Fact]
    public void Automatic_import_is_off_by_default()
    {
        var settings = new VnManagerUserSettings();

        Assert.False(settings.AutomaticImport);
        Assert.Empty(settings.AutomaticImportFolders);
        Assert.Equal(new ArchiveImportOptions(string.Empty, true, true, true, true), settings.ToAutomaticImportOptions());
    }

    [Fact]
    public void Manual_and_automatic_options_do_not_replace_each_other()
    {
        var manual = new ArchiveImportOptions(@"K:\Manual", false, true, false, false);
        _fixture.UserSettings.SetImportOptions(manual);
        _fixture.Settings.BeginEdit();
        Import.IsEnabled = true;
        Import.AddFolder(@"K:\Auto");
        Import.IncludeRar = false;
        Import.IncludeSubfolders = false;
        _fixture.Settings.EndEdit();

        Assert.Equal(manual, _fixture.UserSettings.ToImportOptions());

        _fixture.UserSettings.SetImportOptions(manual with { Folder = @"L:\" });

        Assert.True(_fixture.UserSettings.AutomaticImport);
        Assert.Equal([@"K:\Auto"], _fixture.UserSettings.AutomaticImportFolders);
        Assert.Equal(new ArchiveImportOptions(string.Empty, true, false, true, false), _fixture.UserSettings.ToAutomaticImportOptions());
        Assert.Equal(1, _saves);
    }

    [Fact]
    public void Options_confirmed_while_the_page_is_open_are_kept()
    {
        _fixture.Settings.BeginEdit();
        Import.IncludeZip = false;
        _fixture.UserSettings.SetImportOptions(new ArchiveImportOptions(@"K:\Later", true, true, true, true));

        _fixture.Settings.EndEdit();

        Assert.Equal(@"K:\Later", _fixture.UserSettings.ImportFolder);
    }

    [Fact]
    public void Enabled_import_needs_a_folder_and_a_type()
    {
        _fixture.Settings.BeginEdit();
        Import.IsEnabled = true;
        Import.IncludeZip = Import.IncludeRar = Import.IncludeSevenZip = false;

        Assert.False(_fixture.Settings.VerifySettings(out var errors));
        Assert.Equal(["Importação > Pastas: adicione ao menos uma pasta.", "Importação > Tipos de arquivo: marque ao menos um tipo."], errors);

        Import.IsEnabled = false;
        Assert.True(_fixture.Settings.VerifySettings(out _));
    }

    [Fact]
    public void Added_folder_must_exist_but_a_saved_one_may_be_missing()
    {
        _fixture.UserSettings.AutomaticImport = true;
        _fixture.UserSettings.AutomaticImportFolders.Add(@"Z:\missing\saved");
        _fixture.Settings.BeginEdit();
        Assert.True(_fixture.Settings.VerifySettings(out _));

        Import.AddFolder(@"Z:\missing\new");
        Import.AddFolder(Path.GetTempPath());

        Assert.False(_fixture.Settings.VerifySettings(out var errors));
        Assert.Equal([@"Importação > Pastas: a pasta Z:\missing\new não existe."], errors);
    }

    [Fact]
    public void Repeated_folder_is_added_once()
    {
        _fixture.Settings.BeginEdit();
        Import.AddFolder(@"K:\VN");
        Import.AddFolder(@"k:\vn\");

        Assert.Equal([@"K:\VN"], Import.Folders);
    }

    [Fact]
    public void Cancel_restores_the_saved_options()
    {
        _fixture.Settings.BeginEdit();
        Import.IsEnabled = true;
        Import.AddFolder(@"K:\VN");

        _fixture.Settings.CancelEdit();

        Assert.False(Import.IsEnabled);
        Assert.Empty(Import.Folders);
        Assert.False(_fixture.UserSettings.AutomaticImport);
    }

    [Fact]
    public void Saving_another_tab_does_not_write_user_settings()
    {
        _fixture.Settings.BeginEdit();
        _fixture.Settings.Values.InstallerLogDays = "20";

        _fixture.Settings.EndEdit();

        Assert.Equal(0, _saves);
    }

    [Fact]
    public void Corrupted_file_is_announced_and_recreated_only_after_confirmation()
    {
        CorruptFile();

        _fixture.Settings.BeginEdit();
        Assert.Equal(
            "O arquivo de configuração config.json está corrompido. A aba Importação mostra os valores padrão; salve para recriá-lo.",
            _fixture.Settings.LoadWarning);
        Assert.False(Import.IsEnabled);

        _fixture.Settings.EndEdit();
        Assert.Equal((0, false), (_saves, File.Exists(_fixture.PathOf("config.json.bak"))));

        _fixture.Prompts.ReplaceInvalidFiles = true;
        _fixture.Settings.EndEdit();

        Assert.Equal(["config.json", "config.json"], _fixture.Prompts.ConfirmedFiles);
        Assert.Equal(1, _saves);
        Assert.Equal("{ broken", _fixture.Read("config.json.bak"));
    }

    [Fact]
    public void Corrupted_file_is_announced_beside_other_invalid_files()
    {
        CorruptFile();
        _fixture.Write("disk-image.json", "{ broken");

        _fixture.Settings.BeginEdit();

        Assert.StartsWith("Não foi possível ler disk-image.json. Os campos mostram os valores padrão.\nO arquivo de configuração config.json está corrompido.", _fixture.Settings.LoadWarning);
    }

    [Fact]
    public void File_in_use_is_not_replaced_by_the_default_values()
    {
        _fixture.LoadUserSettings = () => throw new IOException("Configured failure.");
        _fixture.Settings.BeginEdit();
        Assert.Equal("Não foi possível ler config.json. Os campos mostram os valores padrão.", _fixture.Settings.LoadWarning);

        _fixture.LoadUserSettings = () => _fixture.UserSettings;
        Import.IncludeZip = false;
        _fixture.Settings.EndEdit();

        Assert.Equal(0, _saves);
        Assert.Equal(["config.json"], _fixture.Prompts.FailedFiles);
    }

    private void CorruptFile()
    {
        _fixture.Write("config.json", "{ broken");
        _fixture.LoadUserSettings = () => throw new FormatException("Configured failure.");
    }

    [Fact]
    public void Save_failure_is_shown_and_the_files_are_still_saved()
    {
        _fixture.SaveUserSettings = _ => throw new IOException("Configured failure.");
        _fixture.Settings.BeginEdit();
        Import.IncludeZip = false;
        _fixture.Settings.Values.InstallerLogDays = "20";

        _fixture.Settings.EndEdit();

        Assert.Equal(["config.json"], _fixture.Prompts.FailedFiles);
        Assert.Contains("20", _fixture.Read("settings.json"));
    }
}
