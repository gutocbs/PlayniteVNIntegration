using System.Collections.Generic;

namespace VnManager.PlaynitePlugin.Settings;

/// <summary>Windows opened by the settings page; selections return null or empty when cancelled.</summary>
internal interface ISettingsPrompts
{
    string SelectFolder(string initial);
    string SelectExecutable(string initial);
    bool ConfirmReplacingInvalidFile(string fileName);
    void ShowSaveFailure(IReadOnlyCollection<string> fileNames);
}
