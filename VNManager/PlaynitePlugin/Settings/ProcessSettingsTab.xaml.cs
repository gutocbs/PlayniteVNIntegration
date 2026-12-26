using System.Windows;
using System.Windows.Controls;
using VnManager.PlayniteInstallation.Configuration;

namespace VnManager.PlaynitePlugin.Settings;

public partial class ProcessSettingsTab : UserControl
{
    public ProcessSettingsTab() => InitializeComponent();

    private VnManagerSettings Settings => (VnManagerSettings)DataContext;

    private void AddRuleClick(object sender, RoutedEventArgs e)
    {
        var rule = new ExecutableRuleValues();
        FinishEditing();
        Settings.Values.ExecutableRules.Add(rule);
        RulesGrid.SelectedItem = rule;
        RulesGrid.UpdateLayout(); // The cell only exists after the layout.
        RulesGrid.CurrentCell = new DataGridCellInfo(rule, RulesGrid.Columns[0]);
        RulesGrid.Focus();
        RulesGrid.BeginEdit();
    }

    private void RemoveRuleClick(object sender, RoutedEventArgs e)
    {
        if (RulesGrid.SelectedItem is not ExecutableRuleValues rule) return;
        FinishEditing();
        Settings.Values.ExecutableRules.Remove(rule);
    }

    private void FinishEditing() => RulesGrid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true);
}
