using System;
using System.Collections.Generic;

namespace VnManager.PlaynitePlugin.Settings;

/// <summary>Windows opened by the settings page; selections return null or empty when cancelled.</summary>
internal interface ISettingsPrompts
{
    string SelectFolder(string initial);
    string SelectExecutable(string initial);
    bool ConfirmReplacingInvalidFile(string fileName);
    void ShowSaveFailure(IReadOnlyCollection<string> fileNames);

    /// <summary>Runs the action outside the window thread and returns when it ends.</summary>
    void RunWithProgress(string text, Action action);
    bool ConfirmOpeningDriveProgram(string message);
    void ShowDriveWarning(string message);
    void OpenProgram(string path);

    /// <summary>Shows the folder in the Explorer; <paramref name="selectedFile"/> may be null.</summary>
    void OpenFolder(string directory, string selectedFile);
    void ShowMissingLogs();
}
