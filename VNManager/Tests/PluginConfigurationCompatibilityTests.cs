using System.Text.Json.Nodes;
using Launcher.LocaleEmulator;
using Launcher.Logging;
using Launcher.NoRegionLoader;
using Launcher.ProcessManagement;
using VnManager.PlayniteInstallation.Configuration;

namespace Launcher.Tests;

/// <summary>The files written by the settings page must stay readable by the supervisor and the installer.</summary>
public sealed class PluginConfigurationCompatibilityTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("VnManager.Tests.").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void Saved_files_are_read_by_their_consumers()
    {
        var store = new PluginConfigurationStore(PathOf("settings.json"), _directory);
        var original = store.Load();
        var edited = original.Values.Clone();
        edited.StagingRoot = @"K:\Staging";
        edited.PortableLibraryRoot = @"K:\Games";
        edited.InstallerLogDays = "20";
        edited.VirtualCloneDriveExecutable = @"C:\VCDMount.exe";
        edited.MountTimeoutSeconds = "45";
        edited.VirtualDriveLetters = ['K', 'V'];
        edited.LocaleEmulatorExecutable = @"D:\LEProc.exe";
        edited.LocaleEmulatorProfileId = "profile";
        edited.NoRegionLoaderExecutable = @"D:\NoRegion.exe";
        edited.MonitorProcesses = "rugp.exe\r\nmalie.exe";
        edited.GameStartTimeoutSeconds = "100";
        edited.MonitorWindowSeconds = "0";
        edited.CleanupProcesses = "helper.exe";
        edited.CleanupServices = "UCManSvc";
        edited.LauncherLogDays = "30";
        edited.ExecutableRules.Add(new ExecutableRuleValues { Name = "rugp.exe", CleanupProcesses = "a.exe, b.exe" });

        Assert.Equal(6, store.Save(original, edited, _ => false).Saved.Count);

        var localeEmulator = LocaleEmulatorOptionsLoader.Load(PathOf("locale-emulator.json"));
        Assert.Equal((@"D:\LEProc.exe", "profile", TimeSpan.FromSeconds(1)), (localeEmulator.LocaleEmulatorExecutable, localeEmulator.ProfileId, localeEmulator.PollingInterval));
        var noRegionLoader = NoRegionLoaderOptionsLoader.Load(PathOf("no-region-loader.json"));
        Assert.Equal((@"D:\NoRegion.exe", TimeSpan.FromSeconds(1)), (noRegionLoader.NoRegionLoaderExecutable, noRegionLoader.PollingInterval));
        var processes = ProcessManagementOptionsLoader.Load(PathOf("process-management.json"));
        Assert.Equal(["rugp.exe", "malie.exe"], processes.MonitorProcesses);
        Assert.Equal((100, 0), (processes.GlobalTimeout, processes.PreferredProcessDetectionWindowSeconds));
        Assert.Equal(["helper.exe"], processes.GlobalCleanupProcesses);
        Assert.Equal(["UCManSvc"], processes.GlobalCleanupServices);
        var rule = Assert.Single(processes.Executables);
        Assert.Null(rule.Timeout);
        Assert.Equal(["a.exe", "b.exe"], rule.CleanupProcesses);
        Assert.Equal(30, LoggingOptionsLoader.LoadOrDefault(PathOf("logging.json")).MaxLogFiles);

        var settings = Json("settings.json");
        Assert.Equal((@"K:\Staging", @"K:\Games", 20), ((string?)settings["StagingRoot"], (string?)settings["PortableLibraryRoot"], (int)settings["MaxLogFiles"]!));
        var disk = Json("disk-image.json");
        Assert.Equal(@"C:\VCDMount.exe", (string?)disk["VirtualCloneDriveExecutable"]);
        Assert.Equal("""["K","V"]""", disk["VirtualDriveLetters"]!.ToJsonString());
        Assert.Equal(TimeSpan.FromSeconds(45), TimeSpan.Parse((string)disk["MountReadinessTimeout"]!));
        Assert.Equal(TimeSpan.FromSeconds(3), TimeSpan.Parse((string)disk["AutoPlayObservationWindow"]!));
        Assert.Equal(TimeSpan.FromMilliseconds(250), TimeSpan.Parse((string)disk["ReadinessPollInterval"]!));
    }

    [Fact]
    public void Saving_an_incomplete_file_writes_the_values_shown_on_the_screen()
    {
        File.WriteAllText(PathOf("process-management.json"), """{"monitorProcesses":["a.exe"],"globalTimeout":null}""");
        File.WriteAllText(PathOf("disk-image.json"), """{"VirtualCloneDriveExecutable":"C:\\VCDMount.exe"}""");
        var store = new PluginConfigurationStore(PathOf("settings.json"), _directory);
        var original = store.Load();
        var edited = original.Values.Clone();
        edited.MonitorProcesses = "b.exe";
        edited.AutoPlayWindowSeconds = "4";

        store.Save(original, edited, _ => false);

        Assert.Equal(120, ProcessManagementOptionsLoader.Load(PathOf("process-management.json")).GlobalTimeout);
        Assert.Equal("00:00:30", (string?)Json("disk-image.json")["MountReadinessTimeout"]);
    }

    private string PathOf(string fileName) => Path.Combine(_directory, fileName);

    private JsonObject Json(string fileName) => JsonNode.Parse(File.ReadAllText(PathOf(fileName)))!.AsObject();
}
