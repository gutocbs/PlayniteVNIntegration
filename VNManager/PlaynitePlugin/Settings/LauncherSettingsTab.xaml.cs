using System.Windows;
using System.Windows.Controls;

namespace VnManager.PlaynitePlugin.Settings;

public partial class LauncherSettingsTab : UserControl
{
    public LauncherSettingsTab() => InitializeComponent();

    private VnManagerSettings Settings => (VnManagerSettings)DataContext;

    private void BrowseLocaleEmulatorClick(object sender, RoutedEventArgs e) =>
        Settings.Values.LocaleEmulatorExecutable = Settings.BrowseExecutable(Settings.Values.LocaleEmulatorExecutable);

    private void BrowseNoRegionLoaderClick(object sender, RoutedEventArgs e) =>
        Settings.Values.NoRegionLoaderExecutable = Settings.BrowseExecutable(Settings.Values.NoRegionLoaderExecutable);
}
