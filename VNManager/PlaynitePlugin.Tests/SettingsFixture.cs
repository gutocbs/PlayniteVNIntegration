using System;
using System.Collections.Generic;
using System.IO;
using Playnite.SDK;
using VnManager.PlayniteInstallation.Configuration;
using VnManager.PlaynitePlugin.Importing;
using VnManager.PlaynitePlugin.Settings;

namespace VnManager.PlaynitePlugin.Tests;

/// <summary>A settings page over temporary configuration files.</summary>
internal sealed class SettingsFixture : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "VnManager.Tests." + Guid.NewGuid().ToString("N"));

    public SettingsFixture()
    {
        Directory.CreateDirectory(_directory);
        LoadUserSettings = () => UserSettings;
        Write("LEConfig.xml", """<LEConfig><Profiles><Profile Name="Japanese" Guid="id-1" /><Profile Name="Japanese (Admin)" Guid="id-2" /></Profiles></LEConfig>""");
        Write("settings.json", """{"StagingRoot":"K:\\Staging","PortableLibraryRoot":"K:\\Games"}""");
        Write("locale-emulator.json", $$"""{"localeEmulatorExecutable":"{{PathOf("LEProc.exe").Replace(@"\", @"\\")}}","profileId":"id-2","pollingInterval":"00:00:01"}""");
        Settings = new VnManagerSettings(
            new PluginConfigurationStore(PathOf("settings.json"), _directory),
            () => InstallerRunning,
            Prompts,
            Drives,
            new VnManagerUserSettingsStore(PathOf("config.json"), () => LoadUserSettings(), settings => SaveUserSettings(settings)),
            new LogFolder(PathOf(""), "vnmanager"),
            new LogFolder(PathOf("MissingLogs"), "orchestrator"),
            LogManager.GetLogger());
    }

    public VnManagerSettings Settings { get; }

    public FakePrompts Prompts { get; } = new();

    public FakeVirtualDriveSystem Drives { get; } = new();

    public bool InstallerRunning { get; set; }

    public VnManagerUserSettings UserSettings { get; } = new();

    public Func<VnManagerUserSettings?> LoadUserSettings { get; set; }

    public Action<VnManagerUserSettings> SaveUserSettings { get; set; } = _ => { };

    public string PathOf(string fileName) => Path.Combine(_directory, fileName);

    public string Read(string fileName) => File.ReadAllText(PathOf(fileName));

    public void Write(string fileName, string content) => File.WriteAllText(PathOf(fileName), content);

    public void Dispose()
    {
        foreach (var file in Directory.GetFiles(_directory)) File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(_directory, recursive: true);
    }

    public sealed class FakePrompts : ISettingsPrompts
    {
        public string? Selection { get; set; }
        public bool ReplaceInvalidFiles { get; set; }
        public List<string> ConfirmedFiles { get; } = [];
        public List<string> FailedFiles { get; } = [];

        public string? SelectFolder(string initial) => Selection;
        public string? SelectExecutable(string initial) => Selection;

        public bool ConfirmReplacingInvalidFile(string fileName)
        {
            ConfirmedFiles.Add(fileName);
            return ReplaceInvalidFiles;
        }

        public bool OpenDriveProgram { get; set; }
        public List<string> DriveMessages { get; } = [];
        public List<string> OpenedPrograms { get; } = [];

        public void RunWithProgress(string text, Action action) => action();

        public bool ConfirmOpeningDriveProgram(string message)
        {
            DriveMessages.Add(message);
            return OpenDriveProgram;
        }

        public void ShowDriveWarning(string message) => DriveMessages.Add(message);

        public void OpenProgram(string path) => OpenedPrograms.Add(path);

        public List<(string Directory, string? SelectedFile)> OpenedFolders { get; } = [];
        public int MissingLogMessages { get; private set; }

        public void OpenFolder(string directory, string? selectedFile) => OpenedFolders.Add((directory, selectedFile));

        public void ShowMissingLogs() => MissingLogMessages++;

        public void ShowSaveFailure(IReadOnlyCollection<string> fileNames) => FailedFiles.AddRange(fileNames);
    }
}
