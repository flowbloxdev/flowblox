using System.Collections;
using Avalonia.Controls;
using Avalonia.Data;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Models.FieldSelection;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.ViewModels;
using FlowBlox.UICore.ViewModels.FieldSelection;

namespace FlowBlox.UICore.Avalonia.Views;

/// <summary>
/// Uses the original source discovery/filtering model with native bounded selection grids.
/// </summary>
public partial class FieldSelectionWindow : Window
{
    private readonly FieldSelectionWindowViewModel _model;
    private readonly Dictionary<TabItem, (FieldSelectionMode Mode, DataGrid Grid)> _tabs = [];

    public FieldSelectionWindow(FieldSelectionWindowArgs args)
    {
        InitializeComponent();
        _model = new FieldSelectionWindowViewModel(Complete, args);
        Title = FieldSelectionTexts.Get("Title");
        Heading.Title = FieldSelectionTexts.Get("Header_Title");
        Heading.Description = FieldSelectionTexts.Get("Header_Description");
        BackButton.Content = FieldSelectionTexts.Get("Button_Back");
        ConfirmButton.Content = FieldSelectionTexts.Get("Button_Ok");
        RequiredToggle.Content = FieldSelectionTexts.Get("Required_ToggleHeader");
        RequiredToggle.OnContent = FieldSelectionTexts.Get("Required_On");
        RequiredToggle.OffContent = FieldSelectionTexts.Get("Required_Off");
        RequiredToggle.IsChecked = _model.IsRequired;
        RequiredHint.Text = FieldSelectionTexts.Get("Required_HintShort");
        if (_model.CanSelectFields)
            AddTab(FieldSelectionMode.Fields, "Tab_ProjectFields", _model.FieldRows,
                ("Col_Source", "SourceName"), ("Col_Field", "FieldName"), ("Col_Connected", "IsConnected"));
        if (_model.CanSelectProjectProperties)
            AddTab(FieldSelectionMode.ProjectProperties, "Tab_ProjectProperties", _model.ProjectPropertyRows,
                ("Col_ProjectPropertyName", "Name"), ("Col_ProjectPropertyKey", "Key"), ("Col_ProjectPropertyDescription", "Description"), ("Col_ProjectPropertyValue", "Value"));
        if (_model.CanSelectOptions)
            AddTab(FieldSelectionMode.Options, "Tab_Options", _model.OptionRows,
                ("Col_OptionName", "Name"), ("Col_OptionType", "Type"), ("Col_OptionDescription", "Description"), ("Col_OptionValue", "Value"));
        if (_model.CanSelectInputFiles)
            AddTab(FieldSelectionMode.InputFiles, "Tab_InputFiles", _model.InputFileRows,
                ("Col_ProjectPropertyName", "Name"), ("Col_ProjectPropertyKey", "Key"), ("Col_ProjectPropertyDescription", "Description"), ("Col_ProjectPropertyValue", "Value"));
        if (_model.CanSelectGenerationStrategyData)
            AddTab(FieldSelectionMode.GenerationStrategyData, "Tab_GenerationStrategyData", _model.GenerationStrategyDataRows,
                ("Col_ProjectPropertyName", "Name"), ("Col_ProjectPropertyKey", "Key"), ("Col_ProjectPropertyDescription", "Description"));
        if (_model.CanSelectVault)
            AddTab(FieldSelectionMode.Vault, "Tab_Vault", _model.VaultRows,
                ("Col_ProjectPropertyName", "Name"), ("Col_VaultReference", "Reference"), ("Col_ProjectPropertyDescription", "Description"));
        Modes.ItemsSource = _tabs.Keys.ToArray();
        Modes.SelectedItem = _tabs.FirstOrDefault(tab => tab.Value.Mode == _model.SelectionMode).Key ?? _tabs.Keys.FirstOrDefault();
        Modes.SelectionChanged += (_, _) => RefreshSelection();
        BackButton.Click += (_, _) => Close(false);
        ConfirmButton.Click += (_, _) => Complete(true);
        RefreshSelection();
    }

    public FieldSelectionWindowResult? Result { get; private set; }

    private void AddTab(FieldSelectionMode mode, string header, IEnumerable items, params (string Label, string Member)[] columns)
    {
        var grid = new DataGrid
        {
            Name = "Fields_" + mode,
            ItemsSource = items,
            IsReadOnly = true,
            AutoGenerateColumns = false,
            SelectionMode = _model.MultiSelect ? DataGridSelectionMode.Extended : DataGridSelectionMode.Single,
            CanUserAddRows = false,
            CanUserDeleteRows = false
        };
        foreach (var column in columns)
            grid.Columns.Add(new DataGridTextColumn
            {
                Header = FieldSelectionTexts.Get(column.Label),
                Binding = new Binding(column.Member),
                Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                MinWidth = 100
            });
        grid.SelectionChanged += (_, _) => RefreshSelection();
        grid.DoubleTapped += (_, _) => Complete(true);
        _tabs.Add(new TabItem { Header = FieldSelectionTexts.Get(header), Content = grid }, (mode, grid));
    }

    private void RefreshSelection()
    {
        if (Modes.SelectedItem is not TabItem tab || !_tabs.TryGetValue(tab, out var selected))
            return;
        _model.SelectionMode = selected.Mode;
        RequiredPanel.IsVisible = _model.ShowRequired;
        ConfirmButton.IsEnabled = selected.Grid.SelectedItems.Count > 0;
    }

    private void Complete(bool accepted)
    {
        if (!accepted)
        {
            Close(false);
            return;
        }
        if (Modes.SelectedItem is not TabItem tab || !_tabs.TryGetValue(tab, out var selected) || selected.Grid.SelectedItems.Count == 0)
            return;
        var rows = selected.Grid.SelectedItems.Cast<object>().ToArray();
        Result = new FieldSelectionWindowResult
        {
            SelectionMode = selected.Mode,
            IsRequired = selected.Mode == FieldSelectionMode.Fields && RequiredToggle.IsChecked == true,
            SelectedFields = rows.OfType<FieldRowViewModel>().Select(row => row.FieldElement).ToList(),
            SelectedProjectProperties = rows.OfType<ProjectPropertyRowViewModel>().Select(row => row.ProjectPropertyElement).ToList(),
            SelectedOptions = rows.OfType<OptionRowViewModel>().Select(row => row.OptionElement).ToList(),
            SelectedInputFiles = rows.OfType<InputFileRowViewModel>().Select(row => row.InputFileElement).ToList(),
            SelectedGenerationStrategyData = rows.OfType<GenerationStrategyDataRowViewModel>().Select(row => row.GenerationStrategyDataElement).ToList(),
            SelectedVaultReferences = rows.OfType<FlowBlox.Core.Util.Vault.VaultReference>().Select(row => row.Reference).ToList()
        };
        Close(true);
    }
}
