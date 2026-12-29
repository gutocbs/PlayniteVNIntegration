using System.Windows;
using System.Windows.Controls;

namespace VnManager.PlaynitePlugin.Settings;

public partial class DiskImageSettingsTab : UserControl
{
    public DiskImageSettingsTab() => InitializeComponent();

    private VnManagerSettings Settings => (VnManagerSettings)DataContext;

    private void OpenDriveProgramClick(object sender, RoutedEventArgs e) => Settings.OpenDriveProgram();

    private void BrowseProgramClick(object sender, RoutedEventArgs e) =>
        Settings.Values.VirtualCloneDriveExecutable = Settings.BrowseExecutable(Settings.Values.VirtualCloneDriveExecutable);
}
