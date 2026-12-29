using VnManager.PlayniteInstallation.Importing;
using VnManager.PlaynitePlugin.Importing;

namespace VnManager.PlaynitePlugin.Tests;

public sealed class ArchiveImportViewTests
{
    [Fact]
    public void Options_round_trip_through_the_controls() => StaThread.Run(() =>
    {
        var options = new ArchiveImportOptions(@"K:\Arquivos", IncludeZip: false, IncludeRar: true, IncludeSevenZip: false, IncludeSubfolders: false);
        var view = new ArchiveImportView { Options = options };

        Assert.Equal(@"K:\Arquivos", view.FolderTextBox.Text);
        Assert.False(view.ZipCheckBox.IsChecked);
        Assert.True(view.RarCheckBox.IsChecked);
        Assert.Equal(options, view.Options);

        view.FolderTextBox.Text = @"L:\Outros";
        view.SevenZipCheckBox.IsChecked = true;
        view.SubfoldersCheckBox.IsChecked = true;

        Assert.Equal(options with { Folder = @"L:\Outros", IncludeSevenZip = true, IncludeSubfolders = true }, view.Options);
    });

    [Theory]
    [InlineData(ArchiveImportMode.Import, "Importar", "Cria um jogo não instalado para cada arquivo encontrado.")]
    [InlineData(ArchiveImportMode.UpdatePaths, "Atualizar", "Atualiza o caminho dos jogos não instalados que têm o mesmo nome do arquivo.")]
    internal void Each_mode_has_its_own_texts(ArchiveImportMode mode, string button, string description) => StaThread.Run(() =>
    {
        var view = new ArchiveImportView();

        view.SetMode(mode);

        Assert.Equal(button, view.ConfirmButton.Content);
        Assert.Equal(description, view.DescriptionTextBlock.Text);
    });

    [Fact]
    public void Default_settings_keep_the_behavior_of_the_old_script() =>
        Assert.Equal(new ArchiveImportOptions(string.Empty, true, true, true, true), new VnManagerUserSettings().ToImportOptions());

    [Fact]
    public void Confirmed_options_are_remembered()
    {
        var options = new ArchiveImportOptions(@"K:\Arquivos", false, true, false, false);

        var settings = new VnManagerUserSettings();
        settings.SetImportOptions(options);

        Assert.Equal(options, settings.ToImportOptions());
    }

    [Fact]
    public void Logged_messages_hide_the_selected_folder() =>
        Assert.Equal(
            @"Access to '<path>\sub' was denied.",
            ArchiveImportCommand.HideFolder(@"Access to 'k:\Meus Arquivos\sub' was denied.", @"K:\Meus Arquivos\"));
}
