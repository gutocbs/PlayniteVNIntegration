using System;
using System.Linq;
using VnManager.PlaynitePlugin.Settings;

namespace VnManager.PlaynitePlugin.Tests;

public sealed class VirtualDriveSettingsTests
{
    private readonly FakeVirtualDriveSystem _system = new();

    [Fact]
    public void Current_drives_are_shown()
    {
        var drives = Load();

        Assert.Equal(2, drives.Count);
        Assert.Equal([("Disco 1", 'K'), ("Disco 2", 'V')], drives.Rows.Select(row => (row.Name, row.Letter!.Value)));
        Assert.Null(drives.Warning);
        Assert.False(drives.HasChanged);
        Assert.Equal(Enumerable.Range(0, 16), drives.Counts);
    }

    [Fact]
    public void Changing_the_count_adds_automatic_rows_and_removes_the_last_ones()
    {
        var drives = Load();

        drives.Count = 3;
        Assert.Null(drives.Rows[2].Letter);
        Assert.Equal("Automática", drives.Rows[2].Selected.Name);
        Assert.True(drives.HasChanged);

        drives.Count = 1;
        Assert.Equal('K', Assert.Single(drives.Rows).Letter);

        drives.Count = 2;
        Assert.Equal('V', drives.Rows[1].Letter);
        Assert.False(drives.HasChanged);
    }

    [Fact]
    public void Options_have_free_letters_and_letters_of_these_drives()
    {
        var drives = Load();
        drives.Count = 3;

        var existing = drives.Rows[0].Options.Select(option => option.Name).ToArray();
        Assert.Equal(24, existing.Length);
        Assert.Equal("Automática (K:)", existing[0]);
        Assert.Contains("K:", existing);
        Assert.Contains("V:", existing);
        Assert.DoesNotContain("A:", existing);
        Assert.DoesNotContain("B:", existing);
        Assert.DoesNotContain("C:", existing);
        Assert.Equal("Automática", drives.Rows[2].Options[0].Name);
    }

    [Fact]
    public void Count_is_fixed_without_the_library()
    {
        _system.CanChangeCount = false;

        var drives = Load();

        Assert.Equal((false, true, true), (drives.CanChangeCount, drives.CanChangeLetters, drives.SuggestsProgram));
        Assert.Equal("Não é possível mudar a quantidade por aqui. Defina a quantidade em \"Number of Drives\" no VirtualCloneDrive e abra esta página de novo.", drives.Warning);
    }

    [Fact]
    public void Unreadable_drives_disable_the_section()
    {
        _system.ReadFailure = new InvalidOperationException();

        var drives = Load('K');

        Assert.Equal((false, false, true), (drives.CanChangeCount, drives.CanChangeLetters, drives.SuggestsProgram));
        Assert.Equal("Não foi possível ler os discos virtuais. Confira a instalação do VirtualCloneDrive e abra esta página de novo.", drives.Warning);
        Assert.False(drives.HasChanged);
        Assert.Null(drives.LettersToAdopt);
    }

    [Fact]
    public void Missing_program_keeps_the_saved_letters()
    {
        _system.Letters = [];
        _system.CanChangeCount = false;

        var drives = Load('K');

        Assert.Equal((false, false), (drives.CanChangeCount, drives.CanChangeLetters));
        Assert.Equal("Não foi possível ler os discos virtuais. Confira a instalação do VirtualCloneDrive e abra esta página de novo.", drives.Warning);
        Assert.Null(drives.LettersToAdopt);
    }

    [Fact]
    public void Existing_drive_without_a_letter_offers_no_letter()
    {
        _system.Letters = ['K', null];

        var drives = Load();

        Assert.Equal("Automática", Assert.Single(drives.Rows[1].Options).Name);
    }

    [Fact]
    public void Drives_changed_outside_playnite_are_reported()
    {
        var drives = Load('K');

        Assert.Equal("Os discos mudaram fora do Playnite. Confira e salve para usar os discos atuais.", drives.Warning);
        Assert.Equal((true, true, false), (drives.CanChangeCount, drives.CanChangeLetters, drives.SuggestsProgram));
        Assert.Equal(['K', 'V'], drives.LettersToAdopt!);
    }

    [Fact]
    public void Saved_automatic_drive_stays_automatic_and_shows_its_letter()
    {
        var drives = new VirtualDriveSettings(_system, new FakeLogger());
        drives.Load(['K', 'V'], [1]);

        Assert.Equal(["K:", "Automática (V:)"], drives.Rows.Select(row => row.Selected.Name));
        Assert.Equal([1], drives.AutomaticDrives);
        Assert.False(drives.HasChanged);
        Assert.False(drives.HasChangedAutomaticDrives);

        drives.Rows[0].Letter = null;
        Assert.Equal([0, 1], drives.AutomaticDrives);
        Assert.False(drives.HasChanged);
        Assert.True(drives.HasChangedAutomaticDrives);
    }

    private VirtualDriveSettings Load(params char[] saved)
    {
        var drives = new VirtualDriveSettings(_system, new FakeLogger());
        drives.Load(saved.Length == 0 ? null : saved, null);
        return drives;
    }

    private sealed class FakeLogger : Playnite.SDK.ILogger
    {
        public void Info(string message) { }
        public void Info(Exception exception, string message) { }
        public void Debug(string message) { }
        public void Debug(Exception exception, string message) { }
        public void Warn(string message) { }
        public void Warn(Exception exception, string message) { }
        public void Error(string message) { }
        public void Error(Exception exception, string message) { }
        public void Trace(string message) { }
        public void Trace(Exception exception, string message) { }
    }
}
