using System;
using System.Collections.Generic;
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
        var events = new List<string>();
        var portableDispatcher = new ControlledDispatcher(events);
        var installerDispatcher = new ControlledDispatcher(events);

        PluginInstallWorkflowCoordinator.HandleActivationFailure(
            portableDispatcher,
            () => events.Add("portable-cancel"),
            () => events.Add("portable-notify"));
        PluginInstallWorkflowCoordinator.HandleActivationFailure(
            installerDispatcher,
            () => events.Add("installer-cancel"),
            () => events.Add("installer-notify"));

        Assert.Equal(
            ["portable-cancel", "queue", "installer-cancel", "queue"],
            events);
        portableDispatcher.RunPendingAction();
        installerDispatcher.RunPendingAction();
        Assert.Equal(
            ["portable-cancel", "queue", "installer-cancel", "queue", "portable-notify", "installer-notify"],
            events);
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
