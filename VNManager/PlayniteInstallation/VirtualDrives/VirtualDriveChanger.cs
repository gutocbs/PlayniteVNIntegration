namespace VnManager.PlayniteInstallation.VirtualDrives;

/// <summary>
/// What is in Windows after the change. <c>Letters</c> is null when they are unknown and the saved ones must stay;
/// <c>UnchangedDrives</c> are the drives without the requested letter.
/// </summary>
public sealed record VirtualDriveChangeResult(
    IReadOnlyList<char>? Letters,
    bool CountFailed,
    IReadOnlyList<VirtualDrive> UnchangedDrives,
    Exception? Failure);

public sealed class VirtualDriveChanger(IVirtualDriveSystem system, Action<TimeSpan> wait)
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>Applies one letter per drive, in index order; null leaves the choice to Windows.</summary>
    public VirtualDriveChangeResult Apply(IReadOnlyList<char?> desired)
    {
        if (desired is null) throw new ArgumentNullException(nameof(desired));

        IReadOnlyList<VirtualDrive> drives;
        try
        {
            drives = ChangeCount(desired.Count);
        }
        catch (Exception exception)
        {
            return new VirtualDriveChangeResult(null, true, [], exception);
        }

        Exception? failure = null;
        var letters = LettersToAssign(drives, desired);
        if (letters.Count > 0)
        {
            try
            {
                system.AssignLetters(letters);
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            try
            {
                drives = system.GetDrives();
            }
            catch (Exception exception)
            {
                return new VirtualDriveChangeResult(null, false, [], failure ?? exception);
            }
        }

        return new VirtualDriveChangeResult(
            drives.Where(drive => drive.Letter is not null).Select(drive => drive.Letter!.Value).ToArray(),
            false,
            drives.Where((drive, position) => drive.Letter is null || IsDifferent(drive, desired.ElementAtOrDefault(position))).ToArray(),
            failure);
    }

    private IReadOnlyList<VirtualDrive> ChangeCount(int count)
    {
        var drives = system.GetDrives();
        if (drives.Count == count) return drives;

        system.SetCount(count);
        for (var waited = TimeSpan.Zero; ; waited += PollInterval)
        {
            drives = system.GetDrives();
            var hasCount = drives.Count == count;
            if (hasCount && drives.All(drive => drive.Letter is not null)) return drives;
            if (waited >= Timeout)
            {
                return hasCount ? drives : throw new TimeoutException($"Windows shows {drives.Count} virtual drive(s) instead of {count}.");
            }

            wait(PollInterval);
        }
    }

    private static Dictionary<int, char> LettersToAssign(IReadOnlyList<VirtualDrive> drives, IReadOnlyList<char?> desired)
    {
        // Only a drive that has a letter can be found by its volume to receive another one.
        var requested = drives
            .Select((drive, position) => (Drive: drive, Letter: desired[position]))
            .Where(request => request.Drive.Letter is not null && IsDifferent(request.Drive, request.Letter))
            .ToArray();
        var moved = requested.Select(request => request.Drive).ToArray();
        var letters = requested.ToDictionary(request => request.Drive.Index, request => request.Letter!.Value);

        // Windows may have given a requested letter to a drive that accepts any; that one takes a letter left free.
        var freed = new Queue<char>(moved.Select(drive => drive.Letter!.Value).Except(letters.Values));
        foreach (var holder in drives.Except(moved).Where(drive => drive.Letter is { } letter && letters.ContainsValue(letter)).ToArray())
        {
            if (freed.Count > 0) letters.Add(holder.Index, freed.Dequeue());
        }

        return letters;
    }

    private static bool IsDifferent(VirtualDrive drive, char? desired) => desired is not null && desired != drive.Letter;
}
