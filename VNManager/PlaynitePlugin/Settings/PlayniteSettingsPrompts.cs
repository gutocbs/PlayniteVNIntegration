using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using Playnite.SDK;
using VnManager.PlaynitePlugin.Installation;

namespace VnManager.PlaynitePlugin.Settings;

internal sealed class PlayniteSettingsPrompts(IPlayniteAPI api) : ISettingsPrompts
{
    private const string Caption = "VN Manager";

    public string SelectFolder(string initial) => api.Dialogs.SelectFolder(initial);

    public string SelectExecutable(string initial) =>
        api.Dialogs.SelectFile(InstallationDialogs.ExecutableFileFilter, GetDirectory(initial));

    public bool ConfirmReplacingInvalidFile(string fileName) => api.Dialogs.ShowMessage(
        $"O arquivo {fileName} está inválido. Substituir pelos valores da tela?\n\nUma cópia será guardada em {fileName}.bak.",
        Caption,
        MessageBoxButton.YesNo,
        MessageBoxImage.Warning) == MessageBoxResult.Yes;

    public void ShowSaveFailure(IReadOnlyCollection<string> fileNames) => api.Dialogs.ShowErrorMessage(
        $"Não foi possível salvar: {string.Join(", ", fileNames)}.\n\nConsulte extensions.log.",
        Caption);

    private static string GetDirectory(string path)
    {
        try
        {
            return Path.GetDirectoryName(path) ?? string.Empty;
        }
        catch (Exception exception) when (exception is ArgumentException || exception is PathTooLongException)
        {
            return string.Empty;
        }
    }
}
