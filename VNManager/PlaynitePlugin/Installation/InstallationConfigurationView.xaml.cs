using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VnManager.PlayniteInstallation.Domain;

namespace VnManager.PlaynitePlugin.Installation;

public partial class InstallationConfigurationView : UserControl, INotifyPropertyChanged
{
    private string purpose;
    private string gameDirectory;
    private string executablePath;
    private string extraFilesDirectory;
    private string validationError;
    private IReadOnlyList<PatchOption> patches = Array.Empty<PatchOption>();

    public InstallationConfigurationView()
    {
        InitializeComponent();
        DataContext = this;
    }

    public event PropertyChangedEventHandler PropertyChanged;
    public event EventHandler BrowseGameDirectoryRequested;
    public event EventHandler BrowseExecutableRequested;
    public event EventHandler BrowseExtraFilesDirectoryRequested;
    public event EventHandler CompleteRequested;
    public event EventHandler CancelRequested;

    public string Purpose { get => purpose; set => SetField(ref purpose, value); }
    public string GameDirectory { get => gameDirectory; set => SetField(ref gameDirectory, value); }
    public string ExecutablePath { get => executablePath; set => SetField(ref executablePath, value); }
    public string ExtraFilesDirectory { get => extraFilesDirectory; set => SetField(ref extraFilesDirectory, value); }
    public string ValidationError { get => validationError; set => SetField(ref validationError, value); }

    public bool OpenGameDirectory { get; set; }
    public bool OpenPatchesDirectory { get; set; }
    public Visibility PatchesVisibility => patches.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

    public IReadOnlyList<PatchOption> Patches
    {
        get => patches;
        set
        {
            patches = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Patches)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PatchesVisibility)));
        }
    }

    // A locked folder reads as information: no input frame, and the path takes the space of the missing button.
    internal void SetGameDirectoryEditable(bool editable)
    {
        if (editable) return;
        GameDirectoryTextBox.IsReadOnly = true;
        GameDirectoryTextBox.Background = Brushes.Transparent;
        GameDirectoryTextBox.BorderBrush = Brushes.Transparent;
        GameDirectoryTextBox.Margin = new Thickness(0, 4, 0, 12);
        Grid.SetColumnSpan(GameDirectoryTextBox, 2);
        BrowseGameDirectoryButton.Visibility = Visibility.Collapsed;
    }

    private void BrowseGameDirectoryClick(object sender, RoutedEventArgs e) => BrowseGameDirectoryRequested?.Invoke(this, EventArgs.Empty);
    private void BrowseExecutableClick(object sender, RoutedEventArgs e) => BrowseExecutableRequested?.Invoke(this, EventArgs.Empty);
    private void BrowseExtraFilesDirectoryClick(object sender, RoutedEventArgs e) => BrowseExtraFilesDirectoryRequested?.Invoke(this, EventArgs.Empty);
    private void CompleteClick(object sender, RoutedEventArgs e) => CompleteRequested?.Invoke(this, EventArgs.Empty);
    private void CancelClick(object sender, RoutedEventArgs e) => CancelRequested?.Invoke(this, EventArgs.Empty);

    private void SetField(ref string field, string value, [CallerMemberName] string propertyName = null)
    {
        if (string.Equals(field, value, StringComparison.Ordinal)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
