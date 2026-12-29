using System.Windows;
using System.Windows.Controls;

namespace VnManager.PlaynitePlugin.Settings;

public partial class LogSettingsTab : UserControl
{
    public LogSettingsTab() => InitializeComponent();

    private VnManagerSettings Settings => (VnManagerSettings)DataContext;

    private void OpenLauncherLogsClick(object sender, RoutedEventArgs e) => Settings.OpenLauncherLogs();

    private void OpenInstallerLogsClick(object sender, RoutedEventArgs e) => Settings.OpenInstallerLogs();
}
