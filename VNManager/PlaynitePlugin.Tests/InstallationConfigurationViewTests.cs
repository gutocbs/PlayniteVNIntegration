using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using VNInstallation.Protocol.Contracts;
using VnManager.PlaynitePlugin.Installation;

namespace VnManager.PlaynitePlugin.Tests;

public sealed class InstallationConfigurationViewTests
{
    [Fact]
    public void Only_the_installer_flow_allows_changing_the_game_directory()
    {
        Assert.False(InstallationConfigurationDialog.IsGameDirectoryEditable(InstallationFlowKind.Portable));
        Assert.True(InstallationConfigurationDialog.IsGameDirectoryEditable(InstallationFlowKind.InstallerBacked));
    }

    [Fact]
    public void Locked_game_directory_is_read_only_and_hides_its_browse_button() => RunOnStaThread(() =>
    {
        var view = new InstallationConfigurationView();

        view.SetGameDirectoryEditable(false);

        Assert.True(view.GameDirectoryTextBox.IsReadOnly);
        Assert.Equal(Visibility.Collapsed, view.BrowseGameDirectoryButton.Visibility);
        Assert.False(view.ExecutablePathTextBox.IsReadOnly);
        Assert.False(view.ExtraFilesDirectoryTextBox.IsReadOnly);
    });

    [Fact]
    public void Editable_game_directory_keeps_its_browse_button() => RunOnStaThread(() =>
    {
        var view = new InstallationConfigurationView();

        view.SetGameDirectoryEditable(true);

        Assert.False(view.GameDirectoryTextBox.IsReadOnly);
        Assert.Equal(Visibility.Visible, view.BrowseGameDirectoryButton.Visibility);
    });

    private static void RunOnStaThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception exception) { failure = exception; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
