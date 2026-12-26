using System.Windows;
using System.Windows.Controls;

namespace VnManager.PlaynitePlugin.Settings;

public partial class InstallationSettingsTab : UserControl
{
    public InstallationSettingsTab() => InitializeComponent();

    private VnManagerSettings Settings => (VnManagerSettings)DataContext;

    private void BrowseStagingClick(object sender, RoutedEventArgs e) =>
        Settings.Values.StagingRoot = Settings.BrowseFolder(Settings.Values.StagingRoot);

    private void BrowsePortableClick(object sender, RoutedEventArgs e) =>
        Settings.Values.PortableLibraryRoot = Settings.BrowseFolder(Settings.Values.PortableLibraryRoot);
}
