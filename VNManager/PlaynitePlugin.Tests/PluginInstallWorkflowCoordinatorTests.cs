using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using VNInstallation.Protocol.Contracts;
using VNInstallation.Protocol.Transport;
using VnManager.PlayniteInstallation.Domain;
using VnManager.PlayniteInstallation.Transport;
using VnManager.PlaynitePlugin.Installation;

namespace VnManager.PlaynitePlugin.Tests;

public sealed class PluginInstallWorkflowCoordinatorTests
{
    [Fact]
    public void HandleActivationFailure_requests_cancellation_before_queueing_notification()
    {
        var events = new List<string>();
        var dispatcher = new ControlledDispatcher(events);

        PluginInstallWorkflowCoordinator.HandleActivationFailure(
            dispatcher,
            () => events.Add("cancel"),
            () => events.Add("notify"));

        Assert.Equal(["cancel", "queue"], events);
    }

    [Fact]
    public void HandleActivationFailure_does_not_notify_until_dispatcher_runs_action()
    {
        var notified = false;
        var dispatcher = new ControlledDispatcher();

        PluginInstallWorkflowCoordinator.HandleActivationFailure(
            dispatcher,
            () => { },
            () => notified = true);

        Assert.False(notified);
        dispatcher.RunPendingAction();
        Assert.True(notified);
    }

    [Fact]
    public void Portable_and_installer_failure_paths_delegate_to_the_same_handler()
    {
        AssertContinuationFailure(
            PreparationOutcomeKind.PreparedWithoutInstallerLaunch,
            Task.FromException<DispatchResult>(new InvalidOperationException("portable activation failed")),
            "A configuração portátil não pôde ser iniciada.");
        AssertContinuationFailure(
            PreparationOutcomeKind.Prepared,
            Task.FromResult(new DispatchResult(false, null)),
            "O instalador não pôde ser iniciado.");
    }

    [Fact]
    public void Startup_terminal_outcomes_wait_for_the_ui_dispatcher()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var store = new AtomicTransportFileStore(new TransportPaths(root));
            var requestId = Guid.NewGuid();
            store.WriteInstallationTerminalOutcome(new InstallationTerminalOutcome(
                1, requestId, Guid.NewGuid(), Guid.NewGuid(), InstallationTerminalOutcomeKind.Aborted, "failed", DateTimeOffset.UtcNow));
            var dispatcher = new ControlledDispatcher();
            using var coordinator = new PluginInstallWorkflowCoordinator(null!, root, "unused", dispatcher, null!, null!, null!, null!);

            coordinator.ScheduleTerminalOutcomeApplication();

            Assert.NotNull(store.ReadInstallationTerminalOutcome(requestId));
            dispatcher.RunPendingAction();
            Assert.Null(store.ReadInstallationTerminalOutcome(requestId));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public void A_locked_terminal_outcome_does_not_escape_into_the_ui_dispatcher()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var paths = new TransportPaths(root);
            var store = new AtomicTransportFileStore(paths);
            var requestId = Guid.NewGuid();
            store.WriteInstallationTerminalOutcome(new InstallationTerminalOutcome(
                1, requestId, Guid.NewGuid(), Guid.NewGuid(), InstallationTerminalOutcomeKind.Aborted, "failed", DateTimeOffset.UtcNow));
            var dispatcher = new ControlledDispatcher();
            using var coordinator = new PluginInstallWorkflowCoordinator(null!, root, "unused", dispatcher, null!, null!, null!, null!);
            coordinator.ScheduleTerminalOutcomeApplication();

            // Readable, but it cannot be deleted while this handle is open.
            using (new FileStream(paths.InstallationTerminalOutcomePath(requestId), FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Assert.Null(Record.Exception(dispatcher.RunPendingAction));
            }

            Assert.NotNull(store.ReadInstallationTerminalOutcome(requestId));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    private static void AssertContinuationFailure(
        PreparationOutcomeKind outcomeKind,
        Task<DispatchResult> dispatchCompletion,
        string expectedNotification)
    {
        var events = new List<string>();
        var dispatcher = new ControlledDispatcher(events);
        var registry = new PendingInstallCompletionRegistry();
        var request = new InstallationRequest(1, Guid.NewGuid(), Guid.NewGuid(), "Game", @"K:\Game.rar", "fingerprint", DateTimeOffset.UtcNow);
        var outcome = new PreparationOutcome(1, request.RequestId, Guid.NewGuid(), request.PlayniteGameId, outcomeKind, null, DateTimeOffset.UtcNow);
        Assert.True(registry.TryRegister(
            request.RequestId,
            request.PlayniteGameId,
            _ => { },
            requestCancellation: requestId =>
            {
                events.Add($"cancel:{requestId}");
                return Task.CompletedTask;
            }));

        using var coordinator = new PluginInstallWorkflowCoordinator(
            null!,
            Path.GetTempPath(),
            "unused",
            dispatcher,
            registry,
            _ => dispatchCompletion,
            _ => dispatchCompletion,
            notification => events.Add($"notify:{notification}"));

        coordinator.CompletePreparation(
            request,
            new CancellationTokenSource(),
            Task.FromResult(new PreparationWaitResult(new DispatchResult(true, null), outcome, false, false)));

        Assert.True(SpinWait.SpinUntil(() => dispatcher.HasPendingAction, TimeSpan.FromSeconds(1)));
        Assert.Equal([$"cancel:{request.RequestId}", "queue"], events);
        dispatcher.RunPendingAction();
        Assert.Equal([$"cancel:{request.RequestId}", "queue", $"notify:{expectedNotification}"], events);
    }
    private sealed class ControlledDispatcher(List<string>? events = null) : IUiDispatcher
    {
        private Action? pendingAction;

        public bool HasPendingAction => pendingAction is not null;

        public void BeginInvoke(Action action)
        {
            pendingAction = action;
            events?.Add("queue");
        }

        public T Invoke<T>(Func<T> action) => throw new InvalidOperationException("Unexpected synchronous dispatch.");

        public void RunPendingAction() => (pendingAction ?? throw new InvalidOperationException("No action was queued."))();
    }
}
