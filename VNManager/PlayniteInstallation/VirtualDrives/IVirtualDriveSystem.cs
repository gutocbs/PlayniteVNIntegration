namespace VnManager.PlayniteInstallation.VirtualDrives;

/// <summary>One VirtualCloneDrive drive; <c>Index</c> is its zero-based unit.</summary>
public sealed record VirtualDrive(int Index, char? Letter, bool HasMedia);

/// <summary>Reads and changes the VirtualCloneDrive drives of this computer.</summary>
public interface IVirtualDriveSystem
{
    /// <summary>False when the installed VirtualCloneDrive does not let programs change the number of drives.</summary>
    bool CanChangeCount { get; }

    /// <summary>Current drives ordered by index; throws when they cannot be read.</summary>
    IReadOnlyList<VirtualDrive> GetDrives();

    /// <summary>Letters of every drive in Windows, virtual or not.</summary>
    IReadOnlyCollection<char> GetUsedLetters();

    /// <summary>Asks for a number of drives, which Windows may take a moment to show; throws when refused.</summary>
    void SetCount(int count);

    /// <summary>Gives each drive index its letter. Asks for administrator once and throws <see cref="OperationCanceledException"/> when declined.</summary>
    void AssignLetters(IReadOnlyDictionary<int, char> letters);
}
