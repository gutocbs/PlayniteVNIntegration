using System.Security;
using VNInstallation.Protocol.Contracts;

namespace VnManager.PlayniteInstallation.Domain;

public sealed class NestedArchiveSelectionForm
{
    private readonly string initialDirectory;
    private readonly IReadOnlyList<(NestedArchiveCandidatePrompt Candidate, string MemberPath)> offeredMembers;

    private NestedArchiveSelectionForm(
        string initialDirectory,
        IReadOnlyList<(NestedArchiveCandidatePrompt Candidate, string MemberPath)> offeredMembers)
    {
        this.initialDirectory = initialDirectory;
        this.offeredMembers = offeredMembers;
    }

    public string? SelectedPath { get; private set; }
    public string? SelectedCandidateName { get; private set; }
    public bool CanContinue => SelectedPath != null;

    public static NestedArchiveSelectionForm Create(NestedArchiveSelectionPrompt prompt, string initialDirectory)
    {
        if (prompt is null) throw new ArgumentNullException(nameof(prompt));
        if (!TryGetFullPath(initialDirectory, out var canonicalInitialDirectory))
        {
            throw new ArgumentException("The initial directory is invalid.", nameof(initialDirectory));
        }

        var offeredMembers = new List<(NestedArchiveCandidatePrompt Candidate, string MemberPath)>();
        foreach (var candidate in prompt.Candidates ?? [])
        {
            foreach (var member in candidate.MemberPaths ?? [])
            {
                if (TryGetContainedRarPath(member, canonicalInitialDirectory!, out var canonicalMember)
                    && !ContainsReparsePoint(canonicalInitialDirectory!, canonicalMember!))
                {
                    offeredMembers.Add((candidate, canonicalMember!));
                }
            }
        }

        return new NestedArchiveSelectionForm(canonicalInitialDirectory!, offeredMembers);
    }

    public bool TrySelect(string selectedPath, out NestedArchiveCandidatePrompt? candidate, out string? validationError)
    {
        candidate = null;
        validationError = null;
        if (string.IsNullOrWhiteSpace(selectedPath) || !Path.IsPathRooted(selectedPath))
        {
            validationError = "Selecione um arquivo RAR válido.";
            return false;
        }

        if (!TryGetContainedRarPath(selectedPath, initialDirectory, out var canonicalPath)
            || !File.Exists(canonicalPath)
            || ContainsReparsePoint(initialDirectory, canonicalPath!))
        {
            validationError = "O arquivo selecionado não é um RAR disponível para extração.";
            return false;
        }

        var offered = offeredMembers.FirstOrDefault(member =>
            string.Equals(member.MemberPath, canonicalPath, StringComparison.OrdinalIgnoreCase));
        if (offered.Candidate == null)
        {
            validationError = "O arquivo selecionado não corresponde a uma extração oferecida.";
            return false;
        }

        SelectedPath = canonicalPath;
        SelectedCandidateName = offered.Candidate.DisplayName;
        candidate = offered.Candidate;
        return true;
    }

    private static bool TryGetContainedRarPath(string? path, string initialDirectory, out string? canonicalPath)
    {
        canonicalPath = null;
        if (string.IsNullOrWhiteSpace(path)) return false;

        try
        {
            var resolvedPath = Path.IsPathRooted(path!)
                ? Path.GetFullPath(path!.Trim())
                : Path.GetFullPath(Path.Combine(initialDirectory!, path!.Trim()));
            if (!string.Equals(Path.GetExtension(resolvedPath), ".rar", StringComparison.OrdinalIgnoreCase)
                || !IsContainedBy(resolvedPath, initialDirectory)) return false;

            canonicalPath = resolvedPath;
            return true;
        }
        catch (Exception exception) when (exception is ArgumentException
                                           || exception is NotSupportedException
                                           || exception is PathTooLongException
                                           || exception is SecurityException)
        {
            return false;
        }
    }

    private static bool TryGetFullPath(string? path, out string? fullPath)
    {
        fullPath = null;
        if (string.IsNullOrWhiteSpace(path)) return false;
        try
        {
            fullPath = Path.GetFullPath(path!.Trim());
            return true;
        }
        catch (Exception exception) when (exception is ArgumentException
                                           || exception is NotSupportedException
                                           || exception is PathTooLongException
                                           || exception is SecurityException)
        {
            return false;
        }
    }

    private static bool IsContainedBy(string path, string directory)
    {
        var directoryWithSeparator = directory.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
            ? directory
            : directory + Path.DirectorySeparatorChar;
        return path.StartsWith(directoryWithSeparator, StringComparison.OrdinalIgnoreCase);
    }

    private static bool ContainsReparsePoint(string initialDirectory, string path)
    {
        var currentPath = initialDirectory;
        if (HasReparsePoint(currentPath)) return true;

        var initialDirectoryWithSeparator = initialDirectory.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
            ? initialDirectory
            : initialDirectory + Path.DirectorySeparatorChar;
        var relativePath = path.Substring(initialDirectoryWithSeparator.Length);
        foreach (var component in relativePath.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries))
        {
            currentPath = Path.Combine(currentPath, component);
            if (HasReparsePoint(currentPath)) return true;
        }

        return false;
    }

    private static bool HasReparsePoint(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return false;

        try
        {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            return true;
        }
    }
}
