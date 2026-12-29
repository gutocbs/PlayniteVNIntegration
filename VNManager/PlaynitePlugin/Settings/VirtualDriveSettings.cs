using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using Playnite.SDK;
using VnManager.PlayniteInstallation.VirtualDrives;

namespace VnManager.PlaynitePlugin.Settings;

/// <summary>The "Discos virtuais" section: the drives that Windows has and the changes requested by the user.</summary>
public sealed class VirtualDriveSettings : INotifyPropertyChanged
{
    internal const int MaximumCount = 15;
    internal const string ReadWarning = "Não foi possível ler os discos virtuais. Confira a instalação do VirtualCloneDrive e abra esta página de novo.";
    private const string CountWarning = "Não é possível mudar a quantidade por aqui. Defina a quantidade em \"Number of Drives\" no VirtualCloneDrive e abra esta página de novo.";
    private const string ChangedWarning = "Os discos mudaram fora do Playnite. Confira e salve para usar os discos atuais.";

    private readonly IVirtualDriveSystem _system;
    private readonly ILogger _logger;
    private IReadOnlyList<VirtualDrive> _current = [];
    private IReadOnlyList<DriveLetterOption> _letters = [];
    private IReadOnlyList<int> _savedAutomaticDrives = [];
    private IReadOnlyList<int> _loadedAutomaticDrives = [];

    internal VirtualDriveSettings(IVirtualDriveSystem system, ILogger logger)
    {
        _system = system;
        _logger = logger;
    }

    public event PropertyChangedEventHandler PropertyChanged;

    public IReadOnlyList<int> Counts { get; } = Enumerable.Range(0, MaximumCount + 1).ToArray();

    public ObservableCollection<VirtualDriveRow> Rows { get; } = [];

    public int Count
    {
        get => Rows.Count;
        set
        {
            if (value < 0 || value > MaximumCount || value == Rows.Count) return;
            while (Rows.Count > value) Rows.RemoveAt(Rows.Count - 1);
            while (Rows.Count < value) Rows.Add(CreateRow(Rows.Count));
            Notify(nameof(Count));
        }
    }

    public bool CanChangeCount { get; private set; }

    public bool CanChangeLetters { get; private set; }

    /// <summary>What the user must know about the drives, or null.</summary>
    public string Warning { get; private set; }

    /// <summary>True when the warning is solved in VirtualCloneDrive itself.</summary>
    public bool SuggestsProgram { get; private set; }

    internal bool HasChanged => CanChangeLetters && VirtualDriveValidator.HasChanges(_current, Desired);

    /// <summary>Current letters to save because the saved ones are outdated, or null.</summary>
    internal IReadOnlyList<char> LettersToAdopt { get; private set; }

    internal IReadOnlyList<char?> Desired => Rows.Select(row => row.Letter).ToArray();

    /// <summary>Drives whose letter Windows chooses.</summary>
    internal IReadOnlyList<int> AutomaticDrives => Enumerable.Range(0, Rows.Count).Where(index => Rows[index].Letter is null).ToArray();

    internal bool HasChangedAutomaticDrives => !_loadedAutomaticDrives.SequenceEqual(AutomaticDrives);

    internal void Load(IReadOnlyList<char> savedLetters, IReadOnlyList<int> automaticDrives)
    {
        _savedAutomaticDrives = automaticDrives ?? [];
        var warnings = new List<string>();
        IReadOnlyCollection<char> usedLetters = [];
        LettersToAdopt = null;
        try
        {
            _current = _system.GetDrives();
            usedLetters = _system.GetUsedLetters();
            CanChangeCount = _system.CanChangeCount;
            // Without drives and library, VirtualCloneDrive is missing; the saved letters must wait for it.
            CanChangeLetters = CanChangeCount || _current.Count > 0;
            if (!CanChangeLetters) warnings.Add(ReadWarning);
        }
        catch (Exception exception)
        {
            _logger.Error($"Reading virtual drives failed. Exception='{exception.GetType().FullName}'.");
            _current = [];
            CanChangeLetters = CanChangeCount = false;
            warnings.Add(ReadWarning);
        }

        if (CanChangeLetters)
        {
            if (!CanChangeCount) warnings.Add(CountWarning);
            var currentLetters = LettersOf(_current);
            if (savedLetters is not null && !savedLetters.SequenceEqual(currentLetters))
            {
                LettersToAdopt = currentLetters;
                warnings.Add(ChangedWarning);
            }
        }

        SuggestsProgram = !CanChangeCount;
        Warning = warnings.Count == 0 ? null : string.Join("\n", warnings);
        var ownLetters = LettersOf(_current);
        _letters = Enumerable.Range('C', 'Z' - 'C' + 1)
            .Select(letter => (char)letter)
            .Where(letter => !usedLetters.Contains(letter) || ownLetters.Contains(letter))
            .Select(letter => new DriveLetterOption($"{letter}:", letter))
            .ToArray();
        Rows.Clear();
        for (var index = 0; index < _current.Count; index++) Rows.Add(CreateRow(index));
        _loadedAutomaticDrives = AutomaticDrives;
        Notify(string.Empty);
    }

    /// <summary>Checks the request against the drives of this moment, which may have received an image meanwhile.</summary>
    internal IReadOnlyList<string> Validate(bool isInstallerRunning)
    {
        try
        {
            return VirtualDriveValidator.Validate(_system.GetDrives(), Desired, _system.GetUsedLetters(), isInstallerRunning);
        }
        catch (Exception exception)
        {
            _logger.Error($"Reading virtual drives failed. Exception='{exception.GetType().FullName}'.");
            return ["Imagens de disco > Discos virtuais: não foi possível ler os discos."];
        }
    }

    private VirtualDriveRow CreateRow(int index)
    {
        var isNew = index >= _current.Count;
        var letter = isNew ? null : _current[index].Letter;
        // Windows keeps the current letter of an existing drive, so the option shows it.
        var automatic = new DriveLetterOption(letter is null ? "Automática" : $"Automática ({letter}:)", null);
        IReadOnlyList<DriveLetterOption> options = [automatic, .. isNew || letter is not null ? _letters : []];
        return new VirtualDriveRow($"Disco {index + 1}", options, _savedAutomaticDrives.Contains(index) ? null : letter);
    }

    private static char[] LettersOf(IReadOnlyList<VirtualDrive> drives) =>
        drives.Where(drive => drive.Letter is not null).Select(drive => drive.Letter.Value).ToArray();

    private void Notify(string propertyName) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class VirtualDriveRow : INotifyPropertyChanged
{
    private DriveLetterOption _selected;

    internal VirtualDriveRow(string name, IReadOnlyList<DriveLetterOption> options, char? letter)
    {
        Name = name;
        Options = options;
        _selected = options.FirstOrDefault(option => option.Letter == letter) ?? options[0];
    }

    public event PropertyChangedEventHandler PropertyChanged;

    public string Name { get; }

    public IReadOnlyList<DriveLetterOption> Options { get; }

    // Null comes from a combo box that lost its items and is not a choice of the user.
    public DriveLetterOption Selected
    {
        get => _selected;
        set
        {
            if (value is null || value == _selected) return;
            _selected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Selected)));
        }
    }

    /// <summary>The chosen letter; null lets Windows choose.</summary>
    internal char? Letter
    {
        get => _selected.Letter;
        set => Selected = Options.First(option => option.Letter == value);
    }
}

public sealed class DriveLetterOption(string name, char? letter)
{
    public string Name { get; } = name;

    public char? Letter { get; } = letter;
}
