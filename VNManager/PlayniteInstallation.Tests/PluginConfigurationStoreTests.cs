using System.Text.Json.Nodes;
using VnManager.PlayniteInstallation.Configuration;

namespace VnManager.PlayniteInstallation.Tests;

public sealed class PluginConfigurationStoreTests : IDisposable
{
    private const string DiskImage = "disk-image.json";
    private const string LocaleEmulator = "locale-emulator.json";
    private const string NoRegionLoader = "no-region-loader.json";
    private const string ProcessManagement = "process-management.json";
    private const string Logging = "logging.json";
    private const string Settings = "settings.json";

    private readonly TemporaryDirectory _directory = new();
    private readonly PluginConfigurationStore _store;

    public PluginConfigurationStoreTests()
    {
        _store = new PluginConfigurationStore(PathOf(Settings), _directory.PathOf("Configuration"));
        Write(Settings, """{"LibraryRoot":"K:\\Old","StagingRoot":"K:\\Staging","PortableLibraryRoot":"K:\\Games","MaxLogFiles":20,"IsConfigured":true}""");
        Write(DiskImage, """{"VirtualCloneDriveExecutable":"C:\\VCDMount.exe","MountReadinessTimeout":"00:00:40","AutoPlayObservationWindow":"00:00:04","ReadinessPollInterval":"00:00:00.250"}""");
        Write(LocaleEmulator, """{"localeEmulatorExecutable":"D:\\LEProc.exe","profileId":"profile-1","pollingInterval":"00:00:01"}""");
        Write(NoRegionLoader, """{"noRegionLoaderExecutable":"D:\\NoRegion.exe","pollingInterval":"00:00:02","custom":{"keep":true}}""");
        Write(ProcessManagement, """
            {"monitorProcesses":["rugp.exe","malie.exe"],"preferredProcessDetectionWindowSeconds":6,"globalTimeout":130,
             "globalCleanupProcesses":["helper.exe"],"globalCleanupServices":["UCManSvc"],
             "executables":[{"name":"rugp.exe","timeout":90,"cleanupProcesses":["a.exe","b.exe"],"cleanupServices":["Svc"],"custom":1}]}
            """);
        Write(Logging, """{ "MaxLogFiles": 21 }""");
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Load_reads_every_field()
    {
        var snapshot = _store.Load();
        var values = snapshot.Values;

        Assert.Empty(snapshot.MissingFiles);
        Assert.Empty(snapshot.InvalidFiles);
        Assert.Equal((@"K:\Staging", @"K:\Games", "20"), (values.StagingRoot, values.PortableLibraryRoot, values.InstallerLogDays));
        Assert.Equal((@"C:\VCDMount.exe", "40", "4"), (values.VirtualCloneDriveExecutable, values.MountTimeoutSeconds, values.AutoPlayWindowSeconds));
        Assert.Equal((@"D:\LEProc.exe", "profile-1"), (values.LocaleEmulatorExecutable, values.LocaleEmulatorProfileId));
        Assert.Equal(@"D:\NoRegion.exe", values.NoRegionLoaderExecutable);
        Assert.Equal(("rugp.exe\r\nmalie.exe", "130", "6"), (values.MonitorProcesses, values.GameStartTimeoutSeconds, values.MonitorWindowSeconds));
        Assert.Equal(("helper.exe", "UCManSvc", "21"), (values.CleanupProcesses, values.CleanupServices, values.LauncherLogDays));
        var rule = Assert.Single(values.ExecutableRules);
        Assert.Equal(("rugp.exe", "90", "a.exe, b.exe", "Svc"), (rule.Name, rule.TimeoutSeconds, rule.CleanupProcesses, rule.CleanupServices));
    }

    [Fact]
    public void Legacy_library_root_fills_missing_folders()
    {
        Write(Settings, """{"LibraryRoot":"K:\\Temp"}""");

        var values = _store.Load().Values;

        Assert.Equal(@"K:\Temp\.vn-orchestrator-staging", values.StagingRoot);
        Assert.Equal(@"K:\Temp", values.PortableLibraryRoot);
    }

    [Fact]
    public void Save_without_changes_writes_nothing()
    {
        var before = ReadAll();

        var result = Save(_ => { });

        Assert.Empty(result.Saved);
        Assert.Equal(before, ReadAll());
    }

    [Fact]
    public void Save_writes_only_the_changed_file_and_keeps_other_fields()
    {
        var before = ReadAll();

        var result = Save(values => values.NoRegionLoaderExecutable = @"E:\Other.exe");

        Assert.Equal([NoRegionLoader], result.Saved);
        var json = Json(NoRegionLoader);
        Assert.Equal(@"E:\Other.exe", (string?)json["noRegionLoaderExecutable"]);
        Assert.Equal("00:00:02", (string?)json["pollingInterval"]);
        Assert.True((bool)json["custom"]!["keep"]!);
        Assert.Equal(before.Where(file => file.Key != NoRegionLoader), ReadAll().Where(file => file.Key != NoRegionLoader));
    }

    [Fact]
    public void Save_keeps_legacy_fields_in_settings()
    {
        Save(values => values.StagingRoot = @"L:\Staging");

        var json = Json(Settings);
        Assert.Equal(@"L:\Staging", (string?)json["StagingRoot"]);
        Assert.Equal(@"K:\Old", (string?)json["LibraryRoot"]);
        Assert.True((bool)json["IsConfigured"]!);
    }

    [Fact]
    public void Save_updates_a_field_regardless_of_its_case_without_duplicating_it()
    {
        Write(LocaleEmulator, """{"LocaleEmulatorExecutable":"D:\\LEProc.exe","ProfileId":"profile-1","PollingInterval":"00:00:01"}""");

        Save(values => values.LocaleEmulatorProfileId = "profile-2");

        Assert.Equal(["LocaleEmulatorExecutable", "ProfileId", "PollingInterval"], Json(LocaleEmulator).Select(property => property.Key));
        Assert.Equal("profile-2", (string?)Json(LocaleEmulator)["ProfileId"]);
    }

    [Fact]
    public void Settings_use_the_exact_names_read_by_the_installer()
    {
        Write(Settings, """{"stagingRoot":"K:\\Ignored","PortableLibraryRoot":"K:\\Games","LibraryRoot":"K:\\Old"}""");

        Assert.Equal(@"K:\Old\.vn-orchestrator-staging", _store.Load().Values.StagingRoot);
        Save(values => values.StagingRoot = @"K:\New");

        Assert.Equal(@"K:\New", (string?)Json(Settings)["StagingRoot"]);
    }

    [Fact]
    public void Save_keeps_external_changes_to_untouched_fields()
    {
        var original = _store.Load();
        var edited = original.Values.Clone();
        edited.MonitorProcesses = "new.exe\r\n\r\n other.exe ";
        Write(ProcessManagement, File.ReadAllText(PathOf(ProcessManagement)).Replace("130", "240"));

        _store.Save(original, edited, _ => false);

        Assert.Equal(240, (int)Json(ProcessManagement)["globalTimeout"]!);
        Assert.Equal(["new.exe", "other.exe"], Json(ProcessManagement)["monitorProcesses"]!.AsArray().Select(item => (string?)item));
    }

    [Fact]
    public void Save_keeps_unknown_fields_of_an_edited_rule()
    {
        Save(values =>
        {
            values.ExecutableRules[0].TimeoutSeconds = string.Empty;
            values.ExecutableRules[0].CleanupProcesses = "c.exe";
            values.ExecutableRules.Add(new ExecutableRuleValues { Name = "new.exe", TimeoutSeconds = "10", CleanupServices = "One, Two" });
        });

        var rules = Json(ProcessManagement)["executables"]!.AsArray();
        Assert.Equal(1, (int)rules[0]!["custom"]!);
        Assert.Null(rules[0]!["timeout"]);
        Assert.Equal("c.exe", (string?)Assert.Single(rules[0]!["cleanupProcesses"]!.AsArray()));
        Assert.Equal(10, (int)rules[1]!["timeout"]!);
        Assert.Equal(["One", "Two"], rules[1]!["cleanupServices"]!.AsArray().Select(item => (string?)item));
    }

    [Fact]
    public void Removed_rules_are_deleted()
    {
        Save(values => values.ExecutableRules.Clear());

        Assert.Empty(Json(ProcessManagement)["executables"]!.AsArray());
    }

    [Fact]
    public void Japanese_paths_round_trip()
    {
        Save(values => values.PortableLibraryRoot = @"K:\ゲーム\ação");

        Assert.Equal(@"K:\ゲーム\ação", _store.Load().Values.PortableLibraryRoot);
        Assert.Contains("ゲーム", File.ReadAllText(PathOf(Settings)));
    }

    [Fact]
    public void Fractional_time_is_kept_when_untouched()
    {
        Write(DiskImage, File.ReadAllText(PathOf(DiskImage)).Replace("00:00:04", "00:00:02.500"));
        Assert.Equal("3", _store.Load().Values.AutoPlayWindowSeconds);

        Save(values => values.MountTimeoutSeconds = "75");

        Assert.Equal("00:00:02.500", (string?)Json(DiskImage)["AutoPlayObservationWindow"]);
        Assert.Equal("00:01:15", (string?)Json(DiskImage)["MountReadinessTimeout"]);
    }

    [Fact]
    public void Missing_files_show_defaults_and_are_created_only_when_changed()
    {
        Directory.Delete(_directory.PathOf("Configuration"), recursive: true);
        File.Delete(PathOf(Settings));
        var snapshot = _store.Load();

        Assert.Equal(6, snapshot.MissingFiles.Count);
        Assert.Equal(("30", "120", "14", ""), (snapshot.Values.MountTimeoutSeconds, snapshot.Values.GameStartTimeoutSeconds, snapshot.Values.LauncherLogDays, snapshot.Values.StagingRoot));

        var result = Save(values =>
        {
            values.VirtualCloneDriveExecutable = @"C:\VCDMount.exe";
            values.CleanupServices = "Svc";
        });

        Assert.Equal([DiskImage, ProcessManagement], result.Saved.Order());
        Assert.Equal(
            """{"VirtualCloneDriveExecutable":"C:\\VCDMount.exe","MountReadinessTimeout":"00:00:30","AutoPlayObservationWindow":"00:00:03","ReadinessPollInterval":"00:00:00.250"}""",
            Json(DiskImage).ToJsonString());
        Assert.Equal(120, (int)Json(ProcessManagement)["globalTimeout"]!);
        Assert.False(File.Exists(PathOf(LocaleEmulator)));
    }

    [Theory]
    [InlineData("{ broken")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("""{"VirtualCloneDriveExecutable":"C:\\Partly.exe","MountReadinessTimeout":"soon"}""")]
    public void Invalid_file_is_reported_and_untouched_when_refused(string content)
    {
        Write(DiskImage, content);
        var snapshot = _store.Load();
        Assert.Equal([DiskImage], snapshot.InvalidFiles);
        Assert.Equal((string.Empty, "30"), (snapshot.Values.VirtualCloneDriveExecutable, snapshot.Values.MountTimeoutSeconds));

        var result = Save(values => values.VirtualCloneDriveExecutable = @"C:\New.exe", confirm: false);

        Assert.Equal([DiskImage], result.Skipped);
        Assert.Equal(content, File.ReadAllText(PathOf(DiskImage)));
    }

    [Fact]
    public void Invalid_file_is_backed_up_when_replaced()
    {
        Write(DiskImage, "{ broken");

        var result = Save(values => values.VirtualCloneDriveExecutable = @"C:\New.exe", confirm: true);

        Assert.Equal([DiskImage], result.Saved);
        Assert.Equal("{ broken", File.ReadAllText(PathOf(DiskImage) + ".bak"));
        Assert.Equal(@"C:\New.exe", _store.Load().Values.VirtualCloneDriveExecutable);
    }

    [Fact]
    public void One_failed_file_does_not_stop_the_others()
    {
        File.SetAttributes(PathOf(DiskImage), FileAttributes.ReadOnly);

        var result = Save(values =>
        {
            values.VirtualCloneDriveExecutable = @"C:\New.exe";
            values.LauncherLogDays = "30";
        });

        Assert.Equal([DiskImage], result.Failures.Keys);
        Assert.Equal([Logging], result.Saved);
        Assert.Empty(Directory.GetFiles(_directory.Root, "*.tmp", SearchOption.AllDirectories));
    }

    [Theory]
    [InlineData("KV", """["K","V"]""")]
    [InlineData("VK", """["V","K"]""")]
    [InlineData("", "[]")]
    public void Drive_letters_round_trip_in_order(string letters, string json)
    {
        Assert.Null(_store.Load().Values.VirtualDriveLetters);

        Assert.Equal([DiskImage], Save(values => values.VirtualDriveLetters = letters.ToCharArray()).Saved);

        Assert.Equal(json, Json(DiskImage)["VirtualDriveLetters"]!.ToJsonString());
        Assert.Equal(letters.ToCharArray(), _store.Load().Values.VirtualDriveLetters!);
        Assert.Empty(Save(values => values.VirtualDriveLetters = letters.ToCharArray()).Saved);
    }

    [Fact]
    public void Automatic_drives_round_trip()
    {
        Assert.Null(_store.Load().Values.AutomaticVirtualDrives);

        Assert.Equal([DiskImage], Save(values => values.AutomaticVirtualDrives = [0, 2]).Saved);

        Assert.Equal("[0,2]", Json(DiskImage)["AutomaticVirtualDrives"]!.ToJsonString());
        Assert.Equal([0, 2], _store.Load().Values.AutomaticVirtualDrives!);
        Assert.Empty(Save(values => values.AutomaticVirtualDrives = [0, 2]).Saved);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Changing_another_disk_field_does_not_create_drive_letters(bool fileExists)
    {
        if (!fileExists) File.Delete(PathOf(DiskImage));

        Save(values =>
        {
            values.VirtualCloneDriveExecutable = @"C:\Other.exe";
            values.MountTimeoutSeconds = "50";
        });

        Assert.False(Json(DiskImage).ContainsKey("VirtualDriveLetters"));
        Assert.False(Json(DiskImage).ContainsKey("AutomaticVirtualDrives"));
    }

    [Theory]
    [InlineData("""["KV"]""")]
    [InlineData("""["1"]""")]
    [InlineData("[null]")]
    [InlineData("\"K\"")]
    public void Invalid_drive_letters_make_the_file_invalid(string letters)
    {
        Write(DiskImage, $$"""{"VirtualCloneDriveExecutable":"C:\\VCDMount.exe","VirtualDriveLetters":{{letters}}}""");

        Assert.Equal([DiskImage], _store.Load().InvalidFiles);
    }

    private ConfigurationSaveResult Save(Action<PluginConfigurationValues> edit, bool confirm = false)
    {
        var original = _store.Load();
        var edited = original.Values.Clone();
        edit(edited);
        return _store.Save(original, edited, _ => confirm);
    }

    private string PathOf(string fileName) =>
        _directory.PathOf(fileName == Settings ? Path.Combine("Settings", fileName) : Path.Combine("Configuration", fileName));

    private void Write(string fileName, string content) => _directory.Write(Path.GetRelativePath(_directory.Root, PathOf(fileName)), content);

    private JsonObject Json(string fileName) => JsonNode.Parse(File.ReadAllText(PathOf(fileName)))!.AsObject();

    private Dictionary<string, (string Content, DateTime Written)> ReadAll() =>
        Directory.GetFiles(_directory.Root, "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetFileName(path), path => (File.ReadAllText(path), File.GetLastWriteTimeUtc(path)));
}
