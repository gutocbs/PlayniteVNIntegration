using System;
using System.Windows;
using System.Windows.Controls;
using VnManager.PlayniteInstallation.Importing;

namespace VnManager.PlaynitePlugin.Importing;

public partial class ArchiveImportView : UserControl
{
    public ArchiveImportView() => InitializeComponent();

    public event EventHandler BrowseRequested;
    public event EventHandler ConfirmRequested;
    public event EventHandler CancelRequested;

    internal ArchiveImportOptions Options
    {
        get => new(
            FolderTextBox.Text.Trim(),
            ZipCheckBox.IsChecked == true,
            RarCheckBox.IsChecked == true,
            SevenZipCheckBox.IsChecked == true,
            SubfoldersCheckBox.IsChecked == true);
        set
        {
            FolderTextBox.Text = value.Folder;
            ZipCheckBox.IsChecked = value.IncludeZip;
            RarCheckBox.IsChecked = value.IncludeRar;
            SevenZipCheckBox.IsChecked = value.IncludeSevenZip;
            SubfoldersCheckBox.IsChecked = value.IncludeSubfolders;
        }
    }

    internal string ValidationError { set => ValidationTextBlock.Text = value; }

    internal void SetMode(ArchiveImportMode mode)
    {
        var isImport = mode == ArchiveImportMode.Import;
        DescriptionTextBlock.Text = isImport
            ? "Cria um jogo não instalado para cada arquivo encontrado."
            : "Atualiza o caminho dos jogos não instalados que têm o mesmo nome do arquivo.";
        ConfirmButton.Content = isImport ? "Importar" : "Atualizar";
    }

    private void BrowseClick(object sender, RoutedEventArgs e) => BrowseRequested?.Invoke(this, EventArgs.Empty);
    private void ConfirmClick(object sender, RoutedEventArgs e) => ConfirmRequested?.Invoke(this, EventArgs.Empty);
    private void CancelClick(object sender, RoutedEventArgs e) => CancelRequested?.Invoke(this, EventArgs.Empty);
}
