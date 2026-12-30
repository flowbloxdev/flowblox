using System.Data;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using FlowBlox.Core.Runner.Contracts;
using FlowBlox.Core.Util.Projects;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class ProjectOutputsView : UserControl
{
    private Dictionary<string, List<ProjectOutputDatasetDto>> _outputs = new();

    public ProjectOutputsView() => InitializeComponent();

    public void SetOutputs(Dictionary<string, List<ProjectOutputDatasetDto>>? outputs)
    {
        _outputs = outputs ?? new();
        OutputNames.ItemsSource = _outputs.Keys.ToList();
        OutputNames.SelectedIndex = _outputs.Count > 0 ? 0 : -1;
        RefreshOutput();
    }

    private void OutputNames_SelectionChanged(object? sender, SelectionChangedEventArgs args) => RefreshOutput();

    private void RefreshOutput()
    {
        if (ResultFields == null)
            return;

        ResultFields.Children.Clear();
        ResultsGrid.ItemsSource = null;
        ResultsGrid.Columns.Clear();
        var table = OutputNames.SelectedItem is string name && _outputs.TryGetValue(name, out var datasets)
            ? ProjectOutputTable.Create(datasets)
            : new DataTable();
        EmptyHint.IsVisible = table.Rows.Count == 0 || table.Columns.Count == 0;
        SingleResult.IsVisible = table.Rows.Count == 1 && table.Columns.Count > 0;
        ResultsGrid.IsVisible = table.Rows.Count > 1 && table.Columns.Count > 0;

        foreach (DataColumn column in table.Columns)
        {
            if (table.Rows.Count == 1)
            {
                ResultFields.Children.Add(new Border
                {
                    Classes = { "option-label" },
                    Child = new TextBlock { Text = column.ColumnName }
                });
                ResultFields.Children.Add(new TextBox
                {
                    Text = Convert.ToString(table.Rows[0][column]),
                    IsReadOnly = true,
                    TextWrapping = TextWrapping.Wrap,
                    MinHeight = 80,
                    MaxHeight = 320,
                    Margin = new Thickness(0, 0, 0, 12)
                });
            }
            else
            {
                ResultsGrid.Columns.Add(CreateColumn(column));
            }
        }

        ResultsGrid.ItemsSource = table.DefaultView;
    }

    private DataGridColumn CreateColumn(DataColumn column) => new DataGridTemplateColumn
    {
        Header = column.ColumnName,
        Width = new DataGridLength(1, DataGridLengthUnitType.Star),
        MinWidth = 140,
        ClipboardContentBinding = new Binding($"[{column.Ordinal}]") { Mode = BindingMode.OneWay },
        CellTemplate = new FuncDataTemplate<DataRowView>((row, _) => CreateCell(row, column.Ordinal))
    };

    private Control CreateCell(DataRowView? row, int ordinal)
    {
        var value = row == null ? string.Empty : Convert.ToString(row[ordinal]) ?? string.Empty;
        var tooltip = FlowBloxResourceUtil.GetLocalizedString("ViewContent", typeof(ProjectLauncherTexts));
        var button = new Button
        {
            Classes = { "icon-action" },
            Content = ActionImage.Create("Outputs.Image.ViewContent", 14),
            MinWidth = 26,
            MinHeight = 26,
            Padding = new Thickness(4),
            VerticalAlignment = VerticalAlignment.Center
        };
        ToolTip.SetTip(button, tooltip);
        AutomationProperties.SetName(button, tooltip);
        button.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is not Window owner)
                return;

            var view = new EditContentView(value, isReadOnly: true)
            {
                Icon = owner.Icon,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            await view.ShowDialog<bool>(owner);
        };
        var panel = new DockPanel();
        DockPanel.SetDock(button, Dock.Right);
        panel.Children.Add(button);
        panel.Children.Add(new TextBlock
        {
            Text = value,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 6, 0)
        });
        return panel;
    }
}
