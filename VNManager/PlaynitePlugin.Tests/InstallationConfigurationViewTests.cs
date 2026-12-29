using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VNInstallation.Protocol.Contracts;
using VnManager.PlayniteInstallation.Domain;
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

    [Fact]
    public void Without_patches_the_section_is_collapsed() => RunOnStaThread(() =>
    {
        var view = new InstallationConfigurationView();
        Layout(view);

        Assert.Equal(Visibility.Collapsed, view.PatchesLabel.Visibility);
        Assert.Equal(Visibility.Collapsed, view.PatchesSection.Visibility);
    });

    [Fact]
    public void Unavailable_patch_is_disabled() => RunOnStaThread(() =>
    {
        var view = new InstallationConfigurationView
        {
            Patches = Options(new PatchArchivePrompt("A", "patch_foo.rar", null), new PatchArchivePrompt("B", "antigo.rar", PatchFailureKind.PasswordProtected))
        };
        Layout(view);

        var items = Descendants<CheckBox>(view.PatchList).ToArray();
        Assert.Equal(new[] { true, false }, items.Select(item => item.IsEnabled));
        Assert.All(items, item => Assert.False(item.IsChecked));
        // A plain string would lose its first underscore to the keyboard shortcut.
        Assert.Equal(new[] { "patch_foo.rar", "antigo.rar (protegido por senha)" }, items.Select(item => ((TextBlock)item.Content).Text));
        Assert.Equal(Visibility.Visible, view.PatchesSection.Visibility);
    });

    [Fact]
    public void Checking_a_patch_and_the_options_reaches_the_view() => RunOnStaThread(() =>
    {
        var view = new InstallationConfigurationView { Patches = Options(new PatchArchivePrompt("A", "patch_foo.rar", null)) };
        Layout(view);

        Descendants<CheckBox>(view.PatchList).Single().IsChecked = true;
        view.OpenGameDirectoryCheckBox.IsChecked = true;
        view.OpenPatchesDirectoryCheckBox.IsChecked = true;

        Assert.True(view.Patches.Single().IsSelected);
        Assert.True(view.OpenGameDirectory);
        Assert.True(view.OpenPatchesDirectory);
    });

    [Fact]
    public void Long_patch_list_scrolls() => RunOnStaThread(() =>
    {
        var view = new InstallationConfigurationView
        {
            Patches = Options(Enumerable.Range(1, 40)
                .Select(number => new PatchArchivePrompt(number.ToString(), new string('x', 300) + number + ".rar", null)).ToArray())
        };
        Layout(view);

        Assert.True(view.PatchScroll.ActualHeight <= view.PatchScroll.MaxHeight);
        Assert.True(view.PatchScroll.ScrollableHeight > 0);
        Assert.True(view.ActualHeight < 600, $"Height {view.ActualHeight}");
        Assert.True(view.ActualWidth < 900, $"Width {view.ActualWidth}");
    });

    private static IReadOnlyList<PatchOption> Options(params PatchArchivePrompt[] patches) => PatchOption.Create(
        new InstallationConfigurationPrompt(InstallationFlowKind.Portable, null, null, Array.Empty<string>()) { PatchArchives = patches });

    private static void Layout(FrameworkElement view)
    {
        view.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        view.Arrange(new Rect(view.DesiredSize));
        view.UpdateLayout();
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match) yield return match;
            foreach (var descendant in Descendants<T>(child)) yield return descendant;
        }
    }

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
