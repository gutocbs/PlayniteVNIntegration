using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;

namespace VnManager.PlaynitePlugin.Installation;

public partial class NestedArchiveSelectionView : UserControl, INotifyPropertyChanged
{
    private string purpose;
    private string selectedCandidateName;
    private string validationError;
    private bool canContinue;

    public NestedArchiveSelectionView()
    {
        InitializeComponent();
        DataContext = this;
    }

    public event PropertyChangedEventHandler PropertyChanged;
    public event EventHandler SelectExtractionRequested;
    public event EventHandler ContinueRequested;
    public event EventHandler CancelRequested;

    public string Purpose { get => purpose; set => SetField(ref purpose, value); }
    public string SelectedCandidateName { get => selectedCandidateName; set => SetField(ref selectedCandidateName, value); }
    public string ValidationError { get => validationError; set => SetField(ref validationError, value); }
    public bool CanContinue { get => canContinue; set => SetField(ref canContinue, value); }

    private void SelectExtractionClick(object sender, RoutedEventArgs e) => SelectExtractionRequested?.Invoke(this, EventArgs.Empty);
    private void ContinueClick(object sender, RoutedEventArgs e) => ContinueRequested?.Invoke(this, EventArgs.Empty);
    private void CancelClick(object sender, RoutedEventArgs e) => CancelRequested?.Invoke(this, EventArgs.Empty);

    private void SetField<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
    {
        if (Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}