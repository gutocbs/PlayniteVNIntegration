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
}
