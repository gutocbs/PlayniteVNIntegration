using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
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

    public void RunWithProgress(string text, Action action)
    {
        var progress = api.Dialogs.ActivateGlobalProgress(
            _ => action(),
            new GlobalProgressOptions(text, cancelable: false) { IsIndeterminate = true });
        if (progress.Error is not null) throw progress.Error;
    }

    public bool ConfirmOpeningDriveProgram(string message) =>
        api.Dialogs.ShowMessage(message, Caption, MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;

    public void ShowDriveWarning(string message) =>
        api.Dialogs.ShowMessage(message, Caption, MessageBoxButton.OK, MessageBoxImage.Warning);

    public void OpenProgram(string path)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            // Windows already told the user, or the user declined to run it.
        }
    }

    public void OpenFolder(string directory, string selectedFile)
    {
        using var process = Process.Start("explorer.exe", selectedFile is null ? $"\"{directory}\"" : $"/select,\"{selectedFile}\"");
    }

    public void ShowMissingLogs() => api.Dialogs.ShowMessage("Ainda não há logs nessa pasta.", Caption);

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
