using VNInstallation.Protocol.Transport;

namespace VnManager.PlaynitePlugin.Installation;

internal static class TransportReadIssueLogFormatter
{
    internal static string Format(TransportReadIssue issue) =>
        $"transport-read-issue messageKind={issue.MessageKind} artifact={issue.ArtifactName} reason={issue.Reason} retryable={issue.Retryable} quarantined={issue.Quarantined}";
}
