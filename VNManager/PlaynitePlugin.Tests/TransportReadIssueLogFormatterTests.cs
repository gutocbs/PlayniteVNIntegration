using System;
using System.Collections.Generic;
using System.IO;
using Playnite.SDK;
using VNInstallation.Protocol.Transport;
using VnManager.PlayniteInstallation.Transport;
using VnManager.PlaynitePlugin.Installation;

namespace VnManager.PlaynitePlugin.Tests;

[CollectionDefinition("Playnite log provider", DisableParallelization = true)]
public sealed class PlayniteLogProviderCollection;

[Collection("Playnite log provider")]
public sealed class TransportReadIssueLogFormatterTests
{
    [Fact]
    public void Coordinator_warns_once_with_safe_fields_when_a_result_is_quarantined()
    {
        const string artifact = "12345678-1234-1234-1234-123456789abc.result.json";
        var root = Path.Combine(Path.GetTempPath(), "private-transport", Guid.NewGuid().ToString("N"));
        var paths = new TransportPaths(root);
        Directory.CreateDirectory(paths.OutboxDirectory);
        var logger = new RecordingLogger();
        LogManager.Init(logger);
        try
        {
            File.WriteAllText(Path.Combine(paths.OutboxDirectory, artifact), "{\"private-data\":");

            using var coordinator = new PluginInstallWorkflowCoordinator(
                null!, root, "unused", new UnusedDispatcher(), null!, null!, null!, null!);
            coordinator.ReconcilePendingResults();
            coordinator.ReconcilePendingResults();

            Assert.Equal(
                "transport-read-issue messageKind=InstalledGameResult artifact=12345678-1234-1234-1234-123456789abc.result.json reason=MalformedPayload retryable=False quarantined=True",
                Assert.Single(logger.Warnings));
        }
        finally
        {
            LogManager.Init(null);
            Directory.Delete(root, true);
        }
    }

    private sealed class UnusedDispatcher : IUiDispatcher
    {
        public void BeginInvoke(Action action) => throw new InvalidOperationException("Unexpected dispatch.");
        public T Invoke<T>(Func<T> action) => throw new InvalidOperationException("Unexpected dispatch.");
    }

    private sealed class RecordingLogger : ILogProvider, ILogger
    {
        public List<string> Warnings { get; } = new();

        public ILogger GetLogger(string loggerName) => this;
        public void Warn(string message) => Warnings.Add(message);
        public void Warn(Exception exception, string message) => Warnings.Add($"{exception}: {message}");
        public void Info(string message) { }
        public void Info(Exception exception, string message) { }
        public void Debug(string message) { }
        public void Debug(Exception exception, string message) { }
        public void Error(string message) { }
        public void Error(Exception exception, string message) { }
        public void Trace(string message) { }
        public void Trace(Exception exception, string message) { }
    }
}
