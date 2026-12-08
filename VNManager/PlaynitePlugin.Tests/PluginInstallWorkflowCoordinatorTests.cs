using System;
using System.Collections.Generic;
using System.Threading.Tasks;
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
        AssertActivationFailure(
            Task.FromException<DispatchResult>(new InvalidOperationException("portable activation failed")),
            "portable");
        AssertActivationFailure(
            Task.FromResult(new DispatchResult(false, null)),
            "installer");
    }

    private static void AssertActivationFailure(Task<DispatchResult> completion, string path)
    {
        var events = new List<string>();
        var dispatcher = new ControlledDispatcher(events);

        PluginInstallWorkflowCoordinator.HandleActivationFailure(
            completion,
            dispatcher,
            () => events.Add($"{path}-cancel"),
            () => events.Add($"{path}-notify"));

        Assert.Equal([$"{path}-cancel", "queue"], events);
        dispatcher.RunPendingAction();
        Assert.Equal([$"{path}-cancel", "queue", $"{path}-notify"], events);
    }

    private sealed class ControlledDispatcher(List<string>? events = null) : IResultReadyUiDispatcher
    {
        private Action? pendingAction;

        public void BeginInvoke(Action action)
        {
            pendingAction = action;
            events?.Add("queue");
        }

        public void RunPendingAction() => (pendingAction ?? throw new InvalidOperationException("No action was queued."))();
    }
}
