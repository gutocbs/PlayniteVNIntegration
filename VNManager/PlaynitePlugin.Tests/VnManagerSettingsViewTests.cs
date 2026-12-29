using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using VnManager.PlaynitePlugin.Settings;

namespace VnManager.PlaynitePlugin.Tests;

public sealed class VnManagerSettingsViewTests : IDisposable
{
    private readonly SettingsFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void Each_subject_has_a_scrollable_tab() => StaThread.Run(() =>
    {
        var tabs = CreateView().Tabs.Items.Cast<TabItem>().ToArray();

        Assert.Equal(["Importação", "Instalação", "Imagens de disco", "Launchers", "Processos", "Logs"], tabs.Select(tab => (string)tab.Header));
        Assert.All(tabs, tab => Assert.Single(Descendants<ScrollViewer>(tab)));
    });

    [Fact]
    public void Content_keeps_a_gap_from_both_window_edges() => StaThread.Run(() =>
    {
        var view = CreateView();
        var warning = ((Panel)view.Content).Children.OfType<TextBlock>().Single();
        var contents = view.Tabs.Items.Cast<TabItem>().Select(tab => (FrameworkElement)Descendants<ScrollViewer>(tab).Single().Content);

        Assert.All(contents.Append(warning), content => Assert.Equal((12d, 12d), (content.Margin.Left, content.Margin.Right)));
    });

    [Fact]
    public void Log_tab_explains_the_number() => StaThread.Run(() =>
    {
        var texts = Descendants<TextBlock>((TabItem)CreateView().Tabs.Items[5]).Select(text => text.Text).ToArray();

        Assert.Contains("Cada dia de uso gera um arquivo de log. Com 14, ficam os logs dos 14 dias de uso mais recentes; dias sem uso não contam.", texts);
        Assert.Contains("Aceita de 1 a 365.", texts);
    });

    [Fact]
    public void Every_field_edits_its_own_value() => StaThread.Run(() =>
    {
        var view = CreateView();
        var values = _fixture.Settings.Values;
        var fields = new Dictionary<string, Func<string>>
        {
            ["Extração temporária"] = () => values.StagingRoot,
            ["Jogos portáteis"] = () => values.PortableLibraryRoot,
            ["VirtualCloneDrive"] = () => values.VirtualCloneDriveExecutable,
            ["Tempo máximo para montar (segundos)"] = () => values.MountTimeoutSeconds,
            ["Espera pela reprodução automática (segundos)"] = () => values.AutoPlayWindowSeconds,
            ["Executável do Locale Emulator"] = () => values.LocaleEmulatorExecutable,
            ["Executável do NoRegionLoader"] = () => values.NoRegionLoaderExecutable,
            ["Identificador do perfil"] = () => values.LocaleEmulatorProfileId,
            ["Processos monitorados"] = () => values.MonitorProcesses,
            ["Tempo máximo para o jogo abrir (segundos)"] = () => values.GameStartTimeoutSeconds,
            ["Espera pelos processos monitorados (segundos)"] = () => values.MonitorWindowSeconds,
            ["Encerrar processos"] = () => values.CleanupProcesses,
            ["Parar serviços"] = () => values.CleanupServices,
            ["Dias de log da execução dos jogos"] = () => values.LauncherLogDays,
            ["Dias de log da instalação"] = () => values.InstallerLogDays
        };
        var boxes = view.Tabs.Items.Cast<TabItem>().SelectMany(Descendants<TextBox>).ToDictionary(AutomationProperties.GetName);

        Assert.Equal(fields.Keys.OrderBy(name => name), boxes.Keys.OrderBy(name => name));
        foreach (var field in fields)
        {
            Assert.Equal(field.Value(), boxes[field.Key].Text);
            boxes[field.Key].Text = "edited " + field.Key;
            Assert.Equal("edited " + field.Key, field.Value());
        }
    });

    [Fact]
    public void Profile_is_chosen_by_name_and_survives_a_missing_list() => StaThread.Run(() =>
    {
        var view = CreateView();
        var values = _fixture.Settings.Values;
        var combo = Descendants<ComboBox>((TabItem)view.Tabs.Items[3]).Single();
        var executable = values.LocaleEmulatorExecutable;
        Assert.Equal("id-2", combo.SelectedValue);

        combo.SelectedValue = "id-1";
        Assert.Equal("id-1", values.LocaleEmulatorProfileId);

        values.LocaleEmulatorExecutable = @"C:\nowhere\LEProc.exe";
        ProcessBindings();
        Assert.Equal("id-1", values.LocaleEmulatorProfileId);
        Assert.Equal(Visibility.Collapsed, combo.Visibility);

        values.LocaleEmulatorExecutable = executable;
        ProcessBindings();
        Assert.Equal(Visibility.Visible, combo.Visibility);
        Assert.Equal("id-1", combo.SelectedValue);

        _fixture.Settings.CancelEdit();
        _fixture.Settings.BeginEdit();
        ProcessBindings();
        Assert.Equal("id-2", combo.SelectedValue);
        Assert.Equal("id-2", _fixture.Settings.Values.LocaleEmulatorProfileId);
    });

    [Fact]
    public void Browsing_replaces_only_a_confirmed_path() => StaThread.Run(() =>
    {
        var button = Descendants<Button>((TabItem)CreateView().Tabs.Items[1]).First();

        Click(button);
        Assert.Equal(@"K:\Staging", _fixture.Settings.Values.StagingRoot);

        _fixture.Prompts.Selection = @"L:\Chosen";
        Click(button);
        Assert.Equal(@"L:\Chosen", _fixture.Settings.Values.StagingRoot);
    });

    [Fact]
    public void Rules_can_be_added_and_removed() => StaThread.Run(() =>
    {
        var tab = (TabItem)CreateView().Tabs.Items[4];
        var buttons = Descendants<Button>(tab).ToDictionary(button => (string)button.Content);
        var rules = _fixture.Settings.Values.ExecutableRules;

        Click(buttons["Adicionar"]);
        Click(buttons["Adicionar"]);
        rules[0].Name = "first.exe";
        Descendants<DataGrid>(tab).Single().SelectedItem = rules[1];
        Click(buttons["Remover"]);

        Assert.Equal("first.exe", Assert.Single(rules).Name);
    });

    [Fact]
    public void Added_rule_is_ready_for_typing_and_keeps_the_typed_text() => StaThread.Run(() =>
    {
        var view = CreateView();
        view.Tabs.SelectedIndex = 4;
        var window = new Window { Content = view, Width = 740, Height = 900, Left = -5000, ShowInTaskbar = false, ShowActivated = false };
        window.Show();
        try
        {
            ProcessBindings();
            var tab = (TabItem)view.Tabs.Items[4];
            Click(Descendants<Button>(tab).Single(button => (string)button.Content == "Adicionar"));

            var grid = Descendants<DataGrid>(tab).Single();
            var editor = Assert.IsType<TextBox>(grid.Columns[0].GetCellContent(grid.SelectedItem));
            editor.Text = "typed.exe";

            Assert.Equal("typed.exe", Assert.Single(_fixture.Settings.Values.ExecutableRules).Name);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public void Import_tab_edits_the_automatic_options() => StaThread.Run(() =>
    {
        var import = _fixture.Settings.AutomaticImport;
        var fields = new Dictionary<string, Func<bool>>
        {
            ["Importar jogos automaticamente"] = () => import.IsEnabled,
            ["Incluir subpastas"] = () => import.IncludeSubfolders,
            [".zip"] = () => import.IncludeZip,
            [".rar"] = () => import.IncludeRar,
            [".7z"] = () => import.IncludeSevenZip
        };
        var boxes = Descendants<CheckBox>((TabItem)CreateView().Tabs.Items[0]).ToDictionary(box => (string)box.Content);

        Assert.Equal(fields.Keys.OrderBy(name => name), boxes.Keys.OrderBy(name => name));
        foreach (var field in fields)
        {
            var others = fields.Where(other => other.Key != field.Key).Select(other => other.Value()).ToArray();
            var changed = !field.Value();
            Assert.Equal(!changed, boxes[field.Key].IsChecked);

            boxes[field.Key].IsChecked = changed;

            Assert.Equal(changed, field.Value());
            Assert.Equal(others, fields.Where(other => other.Key != field.Key).Select(other => other.Value()));
        }

        _fixture.Settings.CancelEdit();
        Assert.False(boxes["Importar jogos automaticamente"].IsChecked);
        Assert.True(boxes[".zip"].IsChecked);
    });

    [Fact]
    public void Import_folders_can_be_added_and_removed() => StaThread.Run(() =>
    {
        var tab = (TabItem)CreateView().Tabs.Items[0];
        var buttons = Descendants<Button>(tab).ToDictionary(button => (string)button.Content);
        var list = Descendants<ListBox>(tab).Single();
        Assert.Equal("Pastas", AutomationProperties.GetName(list));

        Click(buttons["Adicionar..."]);
        Click(buttons["Remover"]);
        Assert.Empty(list.Items);

        foreach (var folder in new[] { @"K:\A", @"K:\B" })
        {
            _fixture.Prompts.Selection = folder;
            Click(buttons["Adicionar..."]);
        }

        list.SelectedItem = @"K:\A";
        Click(buttons["Remover"]);

        Assert.Equal([@"K:\B"], _fixture.Settings.AutomaticImport.Folders);
    });

    [Fact]
    public void Each_log_row_opens_its_own_folder() => StaThread.Run(() =>
    {
        _fixture.Write("vnmanager-2026-12-29.log", "");
        var buttons = Descendants<Button>((TabItem)CreateView().Tabs.Items[5]).ToDictionary(AutomationProperties.GetName);
        Assert.All(buttons.Values, button => Assert.Equal("Abrir pasta", button.Content));

        Click(buttons["Abrir pasta de logs da execução dos jogos"]);
        Assert.Equal([(_fixture.PathOf(""), _fixture.PathOf("vnmanager-2026-12-29.log"))], _fixture.Prompts.OpenedFolders);

        Click(buttons["Abrir pasta de logs da instalação"]);
        Assert.Single(_fixture.Prompts.OpenedFolders);
        Assert.Equal(1, _fixture.Prompts.MissingLogMessages);
    });

    [Fact]
    public void Drives_are_edited_in_the_disk_image_tab() => StaThread.Run(() => ShowDiskTab(tab =>
    {
        var combos = VisualDescendants<ComboBox>(tab).ToDictionary(AutomationProperties.GetName);
        Assert.Equal(["Disco 1", "Disco 2", "Quantidade"], combos.Keys.OrderBy(name => name));

        combos["Quantidade"].SelectedItem = 3;
        ProcessBindings();
        combos = VisualDescendants<ComboBox>(tab).ToDictionary(AutomationProperties.GetName);
        Assert.Equal(4, combos.Count);

        combos["Disco 2"].SelectedItem = combos["Disco 2"].Items.Cast<DriveLetterOption>().Single(option => option.Name == "X:");
        Assert.Equal('X', _fixture.Settings.Drives.Rows[1].Letter);
        Assert.All(VisualDescendants<Button>(tab).Where(button => (string)button.Content == "Abrir VirtualCloneDrive"), button => Assert.False(button.IsVisible));
    }));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fixed_count_only_disables_its_own_field(bool hasProgram) => StaThread.Run(() =>
    {
        _fixture.Drives.CanChangeCount = false;
        if (hasProgram) _fixture.Write("VCDPrefs.exe", "");
        _fixture.Write("disk-image.json", $$"""{"VirtualCloneDriveExecutable":"{{_fixture.PathOf("VCDMount.exe").Replace(@"\", @"\\")}}"}""");
        ShowDiskTab(tab =>
        {
            var combos = VisualDescendants<ComboBox>(tab).ToDictionary(AutomationProperties.GetName);
            Assert.False(combos["Quantidade"].IsEnabled);
            Assert.True(combos["Disco 1"].IsEnabled);

            var button = VisualDescendants<Button>(tab).Single(item => (string)item.Content == "Abrir VirtualCloneDrive");
            Assert.Equal(hasProgram, button.IsVisible);
            Click(button);
            Assert.Equal(hasProgram ? [_fixture.PathOf("VCDPrefs.exe")] : [], _fixture.Prompts.OpenedPrograms);
        });
    });

    private void ShowDiskTab(Action<DependencyObject> check)
    {
        var view = CreateView();
        view.Tabs.SelectedIndex = 2;
        var window = new Window { Content = view, Width = 740, Height = 900, Left = -5000, ShowInTaskbar = false, ShowActivated = false };
        window.Show();
        try
        {
            ProcessBindings();
            check(view);
        }
        finally
        {
            window.Close();
        }
    }

    private static IEnumerable<T> VisualDescendants<T>(DependencyObject root) => Enumerable
        .Range(0, VisualTreeHelper.GetChildrenCount(root))
        .Select(index => VisualTreeHelper.GetChild(root, index))
        .SelectMany(child => (child is T match ? new[] { match } : []).Concat(VisualDescendants<T>(child)));

    private VnManagerSettingsView CreateView()
    {
        var view = new VnManagerSettingsView { DataContext = _fixture.Settings };
        _fixture.Settings.BeginEdit();
        ProcessBindings();
        return view;
    }

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static void ProcessBindings() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);

    private static IEnumerable<T> Descendants<T>(DependencyObject root) => LogicalTreeHelper.GetChildren(root)
        .OfType<DependencyObject>()
        .SelectMany(child => (child is T match ? new[] { match } : []).Concat(Descendants<T>(child)));
}
