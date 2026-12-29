using System.Windows;
using System.Windows.Controls;

namespace VnManager.PlaynitePlugin.Settings;

public partial class ImportSettingsTab : UserControl
{
    public ImportSettingsTab() => InitializeComponent();

    private VnManagerSettings Settings => (VnManagerSettings)DataContext;

    private void AddFolderClick(object sender, RoutedEventArgs e)
    {
        var folder = Settings.BrowseFolder(string.Empty);
        if (folder.Length > 0) Settings.AutomaticImport.AddFolder(folder);
    }

    private void RemoveFolderClick(object sender, RoutedEventArgs e)
    {
        if (FoldersList.SelectedItem is string folder) Settings.AutomaticImport.Folders.Remove(folder);
    }
}
