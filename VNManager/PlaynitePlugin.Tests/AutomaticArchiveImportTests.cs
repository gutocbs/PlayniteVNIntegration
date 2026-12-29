using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Playnite.SDK;
using VnManager.PlayniteInstallation.Importing;
using VnManager.PlayniteInstallation.Transport;
using VnManager.PlaynitePlugin.Importing;

namespace VnManager.PlaynitePlugin.Tests;

public sealed class AutomaticArchiveImportTests : IDisposable
{
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "VnManager.Tests." + Guid.NewGuid().ToString("N"))).FullName;
    private readonly QueuedDispatcher _dispatcher = new();
    private readonly FakeLibrary _library = new();
    private readonly RecordingLogger _logger = new();
    private readonly List<(string Message, bool IsProblem)> _notifications = [];
    private readonly VnManagerUserSettings _settings = new() { AutomaticImport = true };
    private readonly string _listPath;
    private readonly AutomaticArchiveImport _import;

    public AutomaticArchiveImportTests()
    {
        _listPath = Path.Combine(_root, "imported-archives.json");
        _settings.AutomaticImportFolders.Add(Directory.CreateDirectory(Path.Combine(_root, "VN")).FullName);
        _import = new AutomaticArchiveImport(
            _dispatcher,
            _library,
            new ImportedArchiveStore(_listPath),
            (message, isProblem) => _notifications.Add((message, isProblem)),
            _logger);
    }

    public void Dispose()
    {
        _import.Dispose();
        foreach (var file in Directory.GetFiles(_root, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task Disabled_import_reads_nothing()
    {
        _settings.AutomaticImport = false;
        _settings.AutomaticImportFolders.Add(Path.Combine(_root, "Missing"));

        await Run();

        Assert.Empty(_notifications);
        Assert.Empty(_logger.Messages);
    }

    [Theory]
    [InlineData(1, "VN Manager: 1 jogo importado.")]
    [InlineData(2, "VN Manager: 2 jogos importados.")]
    public async Task New_games_are_added_and_announced(int count, string message)
    {
        WriteArchives(count);

        await Run();

        Assert.Equal(count, _library.Games.Count);
        Assert.Equal([(message, false)], _notifications);
    }

    [Fact]
    public async Task Nothing_new_shows_nothing()
    {
        WriteArchives(1);
        await Run();
        _notifications.Clear();

        await Run();

        Assert.Single(_library.Games);
        Assert.Empty(_notifications);
    }

    [Fact]
    public async Task Only_the_chosen_types_are_imported()
    {
        WriteArchives(1);
        _settings.AutomaticImportZip = false;

        await Run();

        Assert.Empty(_library.Games);
    }

    [Fact]
    public async Task Missing_folder_is_announced_and_others_are_imported()
    {
        WriteArchives(1);
        var missing = Path.Combine(_root, "Missing");
        _settings.AutomaticImportFolders.Insert(0, missing);

        await Run();

        Assert.Single(_library.Games);
        Assert.Equal(
            [("VN Manager: 1 jogo importado.", false), ($"VN Manager: não foi possível ler a pasta {missing}.", true)],
            _notifications);
    }

    [Fact]
    public async Task Invalid_list_stops_the_import()
    {
        WriteArchives(1);
        File.WriteAllText(_listPath, "{");

        await Run();

        Assert.Empty(_library.Games);
        Assert.Equal([("VN Manager: a lista de arquivos importados está ilegível. Use Importar arquivos no menu para recriá-la.", true)], _notifications);
    }

    [Fact]
    public async Task List_in_use_stops_the_import_without_asking_to_recreate_it()
    {
        WriteArchives(1);
        using var locked = new FileStream(_listPath, FileMode.Create, FileAccess.Write, FileShare.None);

        await Run();

        Assert.Empty(_library.Games);
        Assert.Equal([("VN Manager: não foi possível concluir a importação automática. Consulte extensions.log.", true)], _notifications);
    }

    [Fact]
    public async Task Save_failure_is_announced()
    {
        WriteArchives(1);
        File.WriteAllText(_listPath, """{"Archives":[]}""");
        File.SetAttributes(_listPath, FileAttributes.ReadOnly);

        await Run();

        Assert.Single(_library.Games);
        Assert.Contains(("VN Manager: não foi possível guardar a lista de arquivos importados. Consulte extensions.log.", true), _notifications);
    }

    [Fact]
    public async Task Library_changes_only_on_the_dispatcher()
    {
        WriteArchives(1);

        await _import.Start(UserSettings);
        Assert.Empty(_library.Games);

        _dispatcher.RunPending();
        Assert.Single(_library.Games);
    }

    [Fact]
    public async Task Disposed_import_changes_nothing()
    {
        WriteArchives(1);
        await _import.Start(UserSettings);

        _import.Dispose();
        _dispatcher.RunPending();

        Assert.Empty(_library.Games);
        Assert.Empty(_notifications);
        Assert.False(File.Exists(_listPath));
    }

    [Fact]
    public async Task Logs_have_no_folder_paths()
    {
        WriteArchives(2);
        _library.FailingName = "Game0";
        _settings.AutomaticImportFolders.Add(Path.Combine(_root, "Missing"));
        using var locked = new FileStream(Path.Combine(_root, "VN", "Locked.zip"), FileMode.Create, FileAccess.Write, FileShare.None);

        await Run();

        Assert.Contains(_logger.Messages, message => message.StartsWith("Automatic import finished. Found=3, Imported=1, Moved=0, Skipped=0, Failed=2, FailedFolders=1, DurationMs="));
        Assert.Contains(_logger.Messages, message => message.Contains("Locked.zip"));
        Assert.DoesNotContain(_logger.Messages, message => message.IndexOf(_root, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    [Fact]
    public async Task Corrupted_settings_are_recreated_and_announced()
    {
        WriteArchives(1);
        File.WriteAllText(SettingsPath, "{ broken");
        VnManagerUserSettings? saved = null;

        await _import.Start(new VnManagerUserSettingsStore(SettingsPath, () => throw new FormatException(_root), settings => saved = settings));
        _dispatcher.RunPending();

        Assert.Empty(_library.Games);
        Assert.False(saved!.AutomaticImport);
        Assert.Equal(
            [("VN Manager: o arquivo de configuração config.json estava corrompido e foi recriado com os valores padrão. O antigo foi guardado em config.json.bak. A importação automática foi desligada; ative-a de novo nas configurações do plugin.", true)],
            _notifications);
        Assert.Contains("config.json", Assert.Single(_logger.Messages));
    }

    [Fact]
    public async Task Settings_in_use_are_announced()
    {
        await _import.Start(new VnManagerUserSettingsStore(SettingsPath, () => throw new IOException(_root), _ => { }));

        Assert.Equal([("VN Manager: não foi possível concluir a importação automática. Consulte extensions.log.", true)], _notifications);
        Assert.DoesNotContain(_root, Assert.Single(_logger.Messages));
    }

    private string SettingsPath => Path.Combine(_root, "config.json");

    private VnManagerUserSettingsStore UserSettings => new(SettingsPath, () => _settings, _ => { });

    private async Task Run()
    {
        await _import.Start(UserSettings);
        _dispatcher.RunPending();
    }

    private void WriteArchives(int count)
    {
        for (var index = 0; index < count; index++) File.WriteAllText(Path.Combine(_root, "VN", $"Game{index}.zip"), $"content {index}");
    }

    private sealed class QueuedDispatcher : IUiDispatcher
    {
        private readonly Queue<Action> _pending = new();

        public void BeginInvoke(Action action) => _pending.Enqueue(action);

        public T Invoke<T>(Func<T> action) => throw new InvalidOperationException("Unexpected synchronous dispatch.");

        public void RunPending()
        {
            while (_pending.Count > 0) _pending.Dequeue()();
        }
    }

    private sealed class FakeLibrary : IArchiveGameLibrary
    {
        public Dictionary<Guid, (string Name, string Path)> Games { get; } = [];

        public string? FailingName { get; set; }

        public LibraryGame? Find(Guid gameId) => Games.TryGetValue(gameId, out var game) ? new LibraryGame(gameId, false, game.Path) : null;

        public LibraryGame? FindUninstalledByPath(string archivePath) =>
            Games.Where(game => game.Value.Path == archivePath).Select(game => Find(game.Key)).FirstOrDefault();

        public IReadOnlyList<LibraryGame> FindByName(string name) =>
            Games.Where(game => game.Value.Name == name).Select(game => Find(game.Key)!).ToArray();

        public Guid AddUninstalled(string name, string archivePath)
        {
            if (name == FailingName) throw new IOException("Configured failure in " + archivePath);
            var id = Guid.NewGuid();
            Games.Add(id, (name, archivePath));
            return id;
        }

        public void UpdateInstallDirectory(Guid gameId, string archivePath) => Games[gameId] = (Games[gameId].Name, archivePath);
    }

    private sealed class RecordingLogger : ILogger
    {
        public List<string> Messages { get; } = [];

        public void Info(string message) => Messages.Add(message);
        public void Info(Exception exception, string message) => Messages.Add(message + exception);
        public void Debug(string message) => Messages.Add(message);
        public void Debug(Exception exception, string message) => Messages.Add(message + exception);
        public void Warn(string message) => Messages.Add(message);
        public void Warn(Exception exception, string message) => Messages.Add(message + exception);
        public void Error(string message) => Messages.Add(message);
        public void Error(Exception exception, string message) => Messages.Add(message + exception);
        public void Trace(string message) => Messages.Add(message);
        public void Trace(Exception exception, string message) => Messages.Add(message + exception);
    }
}
