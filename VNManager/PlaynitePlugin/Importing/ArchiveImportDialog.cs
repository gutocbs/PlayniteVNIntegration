using System.IO;
using System.Windows;
using Playnite.SDK;
using VnManager.PlayniteInstallation.Importing;

namespace VnManager.PlaynitePlugin.Importing;

internal sealed class ArchiveImportDialog(IPlayniteAPI api)
{
    /// <summary>Returns the confirmed options, or null when the user cancels.</summary>
    public ArchiveImportOptions Show(ArchiveImportMode mode, ArchiveImportOptions initial)
    {
        var view = new ArchiveImportView { Options = initial };
        view.SetMode(mode);
        var window = api.Dialogs.CreateWindow(new WindowCreationOptions
        {
            ShowCloseButton = true,
            ShowMaximizeButton = false,
            ShowMinimizeButton = false
        });
        window.Title = GetTitle(mode);
        window.Content = view;
        window.Owner = api.Dialogs.GetCurrentAppWindow();
        window.SizeToContent = SizeToContent.WidthAndHeight;
        window.ResizeMode = ResizeMode.NoResize;
        window.WindowStartupLocation = WindowStartupLocation.CenterOwner;

        ArchiveImportOptions confirmed = null;
        view.BrowseRequested += (_, _) =>
        {
            var selected = api.Dialogs.SelectFolder(view.Options.Folder);
            if (!string.IsNullOrWhiteSpace(selected)) view.Options = view.Options with { Folder = selected };
        };
        view.ConfirmRequested += (_, _) =>
        {
            var options = view.Options;
            if (options.Validate(Directory.Exists) is { } error)
            {
                view.ValidationError = error;
                return;
            }

            confirmed = options;
            window.DialogResult = true;
        };
        view.CancelRequested += (_, _) => window.DialogResult = false;

        window.ShowDialog();
        return confirmed;
    }

    internal static string GetTitle(ArchiveImportMode mode) =>
        mode == ArchiveImportMode.Import ? "Importar arquivos" : "Atualizar caminhos";
}
