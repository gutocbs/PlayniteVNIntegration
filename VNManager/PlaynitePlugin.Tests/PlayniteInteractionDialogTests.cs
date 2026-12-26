using System;
using VNInstallation.Protocol.Contracts;
using VnManager.PlayniteInstallation.Domain;
using VnManager.PlayniteInstallation.Transport;
using VnManager.PlaynitePlugin.Installation;

namespace VnManager.PlaynitePlugin.Tests;

public sealed class PlayniteInteractionDialogTests
{
    [Fact]
    public void Show_returns_the_result_produced_through_the_ui_dispatcher()
    {
        var expected = new InteractionDialogResult(InteractionOutcome.Cancelled, null, null);
        var dialog = new PlayniteInteractionDialog(null!, new FixedResultDispatcher(expected));

        Assert.Same(expected, dialog.Show(null!));
    }

    private sealed class FixedResultDispatcher(object result) : IUiDispatcher
    {
        public void BeginInvoke(Action action) => throw new InvalidOperationException("Dialogs must block until the user answers.");
        public T Invoke<T>(Func<T> action) => (T)result;
    }
}
