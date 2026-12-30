using System.Collections;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Layout;
using Avalonia.Media;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.Testing;
using FlowBlox.UICore.Avalonia.Factory.PropertyView;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Models.FieldSelection;
using FlowBlox.UICore.Shared.Utilities;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class TestDefinitionView
{
    private static readonly IBrush InvalidRowBorder = Brush.Parse("#FFD05A5A");
    private static readonly IBrush InvalidRowBackground = Brush.Parse("#18FCE8E8");

    private static Binding ValueBinding(object source, string path, BindingMode mode = BindingMode.OneWay) =>
        new(path) { Source = source, Mode = mode };

    private static void DefineColumns(Grid grid, params (double Width, string? Group)[] columns)
    {
        foreach (var column in columns)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = column.Width < 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(column.Width),
                SharedSizeGroup = column.Group
            });
        }
    }

    private void BuildColumnHeaders()
    {
        DefineColumns(DatasetHeaders, (250, "block"), (100, "execute"), (150, "field"), (230, "mode"), (200, "input"), (-1, null));
        var keys = new[] { "Text_FlowBlock", "Text_Execute", "Text_FieldLabel", "Text_SelectionMode", "Text_UserInputFieldValue", "Text_TestExpectations" };
        for (var index = 0; index < keys.Length; index++)
        {
            var title = new TextBlock { Text = Text(keys[index]), FontWeight = FontWeight.Bold, Margin = new Thickness(0, 0, 5, 0) };
            Grid.SetColumn(title, index);
            DatasetHeaders.Children.Add(title);
            if (index >= keys.Length - 1)
                continue;

            var splitter = new GridSplitter { Width = 2, HorizontalAlignment = HorizontalAlignment.Right, ResizeDirection = GridResizeDirection.Columns, Background = Brushes.LightGray };
            Grid.SetColumn(splitter, index);
            DatasetHeaders.Children.Add(splitter);
        }
    }

    private Control BuildDatasetRow(FlowBlockTestDataset entry)
    {
        var border = new Border { Classes = { "test-dataset-row" }, DataContext = entry };
        border.Bind(IsVisibleProperty, ValueBinding(entry, nameof(entry.UIIsVisibleInCurrentContext)));
        border.Bind(Border.BorderBrushProperty, new Binding(nameof(entry.UIHasFlowBlockValidationErrors))
        {
            Source = entry,
            Converter = new FuncValueConverter<bool, IBrush>(invalid => invalid ? InvalidRowBorder : Brushes.Transparent)
        });
        border.Bind(Border.BackgroundProperty, new Binding(nameof(entry.UIHasFlowBlockValidationErrors))
        {
            Source = entry,
            Converter = new FuncValueConverter<bool, IBrush>(invalid => invalid ? InvalidRowBackground : Brushes.Transparent)
        });
        var row = new Grid();
        DefineColumns(row, (250, "block"), (100, "execute"), (-1, null));
        var label = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        var name = new TextBlock();
        name.Bind(TextBlock.TextProperty, ValueBinding(entry, "FlowBlock.Name"));
        label.Children.Add(name);
        var target = ActionImage.Create("TestDefinition.Image.Target");
        target.Bind(IsVisibleProperty, ValueBinding(entry, nameof(entry.UIIsTargetFlowBlock)));
        ToolTip.SetTip(target, Text("Icon_TargetFlowBlock_Tooltip"));
        label.Children.Add(target);
        label.Children.Add(BuildRequirement(entry, nameof(entry.UIAssociatedFlowBlockRequiredForExecution),
            nameof(entry.UIAssociatedFlowBlockRequirementSatisfied), "Icon_AssociatedFlowBlockRequiredForExecution"));
        row.Children.Add(label);
        var execute = new CheckBox { IsVisible = entry.FlowBlock != null, Margin = new Thickness(0, 5, 0, 0) };
        execute.Bind(ToggleButton.IsCheckedProperty, ValueBinding(entry, nameof(entry.Execute), BindingMode.TwoWay));
        Grid.SetColumn(execute, 1);
        row.Children.Add(execute);
        var fields = new ItemsControl
        {
            ItemsSource = entry.FlowBloxTestConfigurations,
            ItemTemplate = new FuncDataTemplate<FlowBloxFieldTestConfiguration>((configuration, _) => BuildFieldRow(configuration!, entry.FlowBlock != null))
        };
        Grid.SetColumn(fields, 2);
        row.Children.Add(fields);
        border.Child = row;
        return border;
    }

    private Control BuildRequirement(object source, string visibleProperty, string satisfiedProperty, string tooltipPrefix)
    {
        var icon = new ActionImage { Width = 16, Height = 16, Margin = new Thickness(0, 0, 5, 0) };
        var area = new Border { Width = 18, Height = 18, Background = Brushes.Transparent, Child = icon };
        area.Bind(IsVisibleProperty, ValueBinding(source, visibleProperty));
        icon.Bind(ActionImage.ResourceKeyProperty, new Binding(satisfiedProperty)
        {
            Source = source,
            Converter = new FuncValueConverter<bool, string>(satisfied => satisfied
                ? "TestDefinition.Image.RequiredConfigured"
                : source is FlowBlockTestDataset ? "TestDefinition.Image.RequiredBlock" : "TestDefinition.Image.RequiredField")
        });
        area.Bind(ToolTip.TipProperty, new Binding(satisfiedProperty)
        {
            Source = source,
            Converter = new FuncValueConverter<bool, string>(satisfied => Text(tooltipPrefix + (satisfied ? "_Configured_Tooltip" : "_Tooltip")))
        });
        return area;
    }

    private Control BuildFieldRow(FlowBloxFieldTestConfiguration configuration, bool hasFlowBlock)
    {
        var row = new Grid { Margin = new Thickness(0, 0, 0, 5), DataContext = configuration };
        DefineColumns(row, (150, "field"), (230, "mode"), (200, "input"), (-1, null));
        var label = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        var name = new TextBlock();
        name.Bind(TextBlock.TextProperty, ValueBinding(configuration, "FieldElement.Name"));
        label.Children.Add(name);
        label.Children.Add(BuildRequirement(configuration, nameof(configuration.UIRequiredForExecution),
            nameof(configuration.UIRequirementSatisfied), "Icon_UIRequiredForExecution_FieldConfiguration"));
        row.Children.Add(label);
        var mode = new StackPanel { Spacing = 5, Margin = new Thickness(0, 0, 5, 0) };
        mode.Children.Add(EnumSelector(configuration.PossibleSelectionModes, configuration, nameof(configuration.SelectionMode)));
        var index = new TextBox();
        index.Bind(TextBox.TextProperty, ValueBinding(configuration, nameof(configuration.Index), BindingMode.TwoWay));
        index.Bind(IsVisibleProperty, ValueBinding(configuration, nameof(configuration.IsIndexVisible)));
        mode.Children.Add(index);
        Grid.SetColumn(mode, 1);
        row.Children.Add(mode);
        var input = new Grid { ColumnDefinitions = new("*,Auto,Auto"), Margin = new Thickness(0, 0, 5, 0) };
        input.Bind(IsEnabledProperty, new Binding(nameof(configuration.SelectionMode))
        {
            Source = configuration,
            Converter = new FuncValueConverter<FlowBloxTestConfigurationSelectionMode?, bool>(value =>
                value is FlowBloxTestConfigurationSelectionMode.UserInput or FlowBloxTestConfigurationSelectionMode.UserInput_ExpectedValue)
        });
        var text = new TextBox { MaxHeight = 80, TextWrapping = TextWrapping.Wrap };
        text.Bind(TextBox.TextProperty, ValueBinding(configuration, nameof(configuration.UserInput), BindingMode.TwoWay));
        input.Children.Add(text);
        var fields = RowButton("FlowBlox.Image.FieldSelection", Text("Text_SelectionMode_InfoTooltip"));
        fields.Click += async (_, _) => await InsertInputPlaceholderAsync(text);
        Grid.SetColumn(fields, 1);
        input.Children.Add(fields);
        var edit = RowButton("FlowBlox.Image.Edit", Text("Text_EditInEditor"));
        edit.Command = ViewModel.EditContentCommand;
        edit.CommandParameter = configuration;
        Grid.SetColumn(edit, 2);
        input.Children.Add(edit);
        Grid.SetColumn(input, 2);
        row.Children.Add(input);
        var expectations = new DockPanel { IsVisible = hasFlowBlock };
        var conditions = RowButton("FlowBlox.Image.Edit", Text("TabItem_Expectations"));
        conditions.Command = ViewModel.EditConditionsCommand;
        conditions.CommandParameter = configuration;
        DockPanel.SetDock(conditions, Dock.Right);
        expectations.Children.Add(conditions);
        var summary = new TextBox { IsReadOnly = true };
        summary.Bind(TextBox.TextProperty, new Binding(nameof(configuration.ExpectationConditions))
        {
            Source = configuration,
            Mode = BindingMode.OneWay,
            Converter = new FuncValueConverter<IEnumerable<ExpectationCondition>, string>(items => string.Join(", ", items ?? []))
        });
        expectations.Children.Add(summary);
        Grid.SetColumn(expectations, 3);
        row.Children.Add(expectations);
        return row;
    }

    private static Button RowButton(string image, string tooltip)
    {
        var button = new Button { Classes = { "icon-action" }, Content = ActionImage.Create(image, 14), Margin = new Thickness(3, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
        ToolTip.SetTip(button, tooltip);
        return button;
    }

    private static ComboBox EnumSelector(IEnumerable values, object source, string property)
    {
        var selector = new ComboBox
        {
            ItemsSource = values,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemTemplate = new FuncDataTemplate<object>((value, _) => new TextBlock { Text = value is Enum item ? item.GetDisplayName() : value?.ToString() })
        };
        selector.Bind(SelectingItemsControl.SelectedItemProperty, ValueBinding(source, property, BindingMode.TwoWay));
        return selector;
    }

    private void ConfigureExpectationColumns()
    {
        ExpectationsGrid.Columns.Add(new DataGridTemplateColumn
        {
            Header = Text("Column_ExpectationTarget"),
            Width = new DataGridLength(200),
            CellTemplate = new FuncDataTemplate<ExpectationCondition>((condition, _) =>
                EnumSelector(Enum.GetValues<ExpectationConditionTarget>(), condition!, nameof(condition.ExpectationConditionTarget)))
        });
        ExpectationsGrid.Columns.Add(new DataGridTemplateColumn
        {
            Header = Text("Column_Index"),
            Width = new DataGridLength(100),
            CellTemplate = new FuncDataTemplate<ExpectationCondition>((condition, _) =>
            {
                var index = new TextBox();
                index.Bind(TextBox.TextProperty, ValueBinding(condition!, nameof(condition.Index), BindingMode.TwoWay));
                index.Bind(IsEnabledProperty, new Binding(nameof(condition.ExpectationConditionTarget))
                {
                    Source = condition,
                    Converter = new FuncValueConverter<ExpectationConditionTarget, bool>(target => target == ExpectationConditionTarget.ValueAtIndex)
                });
                return index;
            })
        });
        ExpectationsGrid.Columns.Add(new DataGridTemplateColumn
        {
            Header = Text("Column_Operator"),
            Width = new DataGridLength(180),
            CellTemplate = new FuncDataTemplate<ExpectationCondition>((condition, _) =>
                EnumSelector(Enum.GetValues<ComparisonOperator>(), condition!, nameof(condition.Operator)))
        });
        ExpectationsGrid.Columns.Add(new DataGridTextColumn
        {
            Header = Text("Column_Value"),
            Width = new DataGridLength(1, DataGridLengthUnitType.Star),
            Binding = new Binding(nameof(ExpectationCondition.Value)) { Mode = BindingMode.TwoWay }
        });
    }

    private async Task InsertInputPlaceholderAsync(TextBox text)
    {
        var picker = new FieldSelectionWindow(new FieldSelectionWindowArgs
        {
            SelectionMode = FieldSelectionMode.Options,
            IsRequired = false,
            HideRequired = true,
            AllowedFieldSelectionModes = [FieldSelectionMode.ProjectProperties, FieldSelectionMode.Options]
        })
        {
            Icon = Icon,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        if (!await picker.ShowDialog<bool>(this) || picker.Result == null)
            return;

        var adapter = new PropertyTextEditor(text);
        if (picker.Result.SelectionMode == FieldSelectionMode.Options)
            PropertyTextInsertion.ApplyOptionElementsToTextBox(picker.Result.SelectedOptions, adapter);
        else
            PropertyTextInsertion.ApplyProjectPropertyElementsToTextBox(picker.Result.SelectedProjectProperties, adapter);
        adapter.Focus();
    }
}
