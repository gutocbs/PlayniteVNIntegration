using VnManager.PlayniteInstallation.VirtualDrives;

namespace VnManager.PlayniteInstallation.Tests;

public sealed class VirtualDriveChangerTests
{
    private readonly FakeSystem _system = new();
    private TimeSpan _waited;

    [Fact]
    public void Automatic_letters_need_no_elevation()
    {
        var result = Apply(null, null);

        Assert.Equal(2, _system.RequestedCount);
        Assert.Null(_system.Assigned);
        Assert.Equal(['K', 'L'], result.Letters!);
        Assert.Empty(result.UnchangedDrives);
        Assert.Null(result.Failure);
    }

    [Fact]
    public void Only_different_letters_are_assigned()
    {
        _system.SetDrives('K', 'L');

        var result = Apply('K', 'V');

        Assert.Null(_system.RequestedCount);
        Assert.Equal(new Dictionary<int, char> { [1] = 'V' }, _system.Assigned);
        Assert.Equal(['K', 'V'], result.Letters!);
    }

    [Fact]
    public void Swapped_letters_use_one_assignment()
    {
        _system.SetDrives('K', 'V');

        Assert.Equal(['V', 'K'], Apply('V', 'K').Letters!);

        Assert.Equal(new Dictionary<int, char> { [0] = 'V', [1] = 'K' }, _system.Assigned);
    }

    [Fact]
    public void New_drive_with_a_chosen_letter()
    {
        _system.SetDrives('K');

        Assert.Equal(['K', 'V'], Apply('K', 'V').Letters!);

        Assert.Equal(2, _system.RequestedCount);
        Assert.Equal(new Dictionary<int, char> { [1] = 'V' }, _system.Assigned);
    }

    [Fact]
    public void Letter_that_windows_gave_to_an_automatic_drive_is_swapped()
    {
        _system.SetDrives('K');

        Assert.Equal(['L', 'K'], Apply('L', null).Letters!);

        Assert.Equal(new Dictionary<int, char> { [0] = 'L', [1] = 'K' }, _system.Assigned);
    }

    [Fact]
    public void Fewer_drives_keep_the_first_letters()
    {
        _system.SetDrives('K', 'V');

        Assert.Equal(['K'], Apply('K').Letters!);

        Assert.Equal(1, _system.RequestedCount);
        Assert.Null(_system.Assigned);
    }

    [Fact]
    public void Every_drive_can_be_removed()
    {
        _system.SetDrives('K');

        Assert.Empty(Apply().Letters!);
    }

    [Fact]
    public void Waits_for_delayed_drives()
    {
        _system.ReadsBeforeCountChanges = 3;

        Assert.Equal(['K'], Apply([null]).Letters!);

        Assert.InRange(_waited, TimeSpan.FromMilliseconds(250), TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void Missing_drives_after_ten_seconds_fail()
    {
        _system.ReadsBeforeCountChanges = int.MaxValue;

        var result = Apply('V');

        Assert.True(result.CountFailed);
        Assert.Null(result.Letters);
        Assert.IsType<TimeoutException>(result.Failure);
        Assert.Null(_system.Assigned);
        Assert.Equal(TimeSpan.FromSeconds(10), _waited);
    }

    [Fact]
    public void Refused_count_fails()
    {
        _system.CountFailure = new InvalidOperationException();

        var result = Apply('V');

        Assert.True(result.CountFailed);
        Assert.Null(result.Letters);
        Assert.Same(_system.CountFailure, result.Failure);
        Assert.Null(_system.Assigned);
    }

    [Fact]
    public void Declined_elevation_keeps_the_current_letters()
    {
        _system.SetDrives('K', 'L');
        _system.AssignFailure = new OperationCanceledException();

        var result = Apply('K', 'V');

        Assert.False(result.CountFailed);
        Assert.Equal(['K', 'L'], result.Letters!);
        Assert.Equal((1, 'L'), (Assert.Single(result.UnchangedDrives).Index, result.UnchangedDrives[0].Letter));
        Assert.Same(_system.AssignFailure, result.Failure);
    }

    [Fact]
    public void Drive_without_a_letter_is_left_out()
    {
        _system.SetDrives('K');
        _system.NewLetters.Clear();

        var result = Apply('K', 'V');

        Assert.False(result.CountFailed);
        Assert.Equal(['K'], result.Letters!);
        Assert.Equal((1, null), (Assert.Single(result.UnchangedDrives).Index, result.UnchangedDrives[0].Letter));
        Assert.Null(_system.Assigned);
        Assert.Equal(TimeSpan.FromSeconds(10), _waited);
    }

    private VirtualDriveChangeResult Apply(params char?[] desired) =>
        new VirtualDriveChanger(_system, time => _waited += time).Apply(desired);

    private sealed class FakeSystem : IVirtualDriveSystem
    {
        private List<char?> _drives = [];
        private List<char?>? _pending;

        public Queue<char> NewLetters { get; } = new(['L', 'M', 'N']);
        public int ReadsBeforeCountChanges { get; set; }
        public Exception? CountFailure { get; set; }
        public Exception? AssignFailure { get; set; }
        public int? RequestedCount { get; private set; }
        public IReadOnlyDictionary<int, char>? Assigned { get; private set; }

        public bool CanChangeCount => true;

        public void SetDrives(params char[] letters) => _drives = letters.Select(letter => (char?)letter).ToList();

        public IReadOnlyList<VirtualDrive> GetDrives()
        {
            if (_pending is not null && ReadsBeforeCountChanges-- <= 0) (_drives, _pending) = (_pending, null);
            return _drives.Select((letter, index) => new VirtualDrive(index, letter, false)).ToArray();
        }

        public IReadOnlyCollection<char> GetUsedLetters() => throw new NotSupportedException();

        public void SetCount(int count)
        {
            if (CountFailure is not null) throw CountFailure;
            RequestedCount = count;
            _pending = _drives.Take(count).ToList();
            while (_pending.Count < count)
            {
                char? letter = _pending.Count == 0 ? 'K' : NewLetters.Count > 0 ? NewLetters.Dequeue() : null;
                _pending.Add(letter);
            }
        }

        public void AssignLetters(IReadOnlyDictionary<int, char> letters)
        {
            if (AssignFailure is not null) throw AssignFailure;
            Assigned = letters;
            foreach (var letter in letters) _drives[letter.Key] = letter.Value;
        }
    }
}
