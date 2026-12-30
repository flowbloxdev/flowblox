using Avalonia.Controls;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Models.FieldSelection;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class InsertTextOrFieldWindow : Window
{
    private FieldElement? _selectedField;
    private bool _required;

    public InsertTextOrFieldWindow(BaseFlowBlock flowBlock, string parameterName)
    {
        InitializeComponent();
        ParameterText.Text = InsertTextOrFieldTexts.Get("LabelParameter") + " " + parameterName;
        SelectedFieldTextBox.Text = InsertTextOrFieldTexts.Get("NoFieldSelected");
        ValueTextBox.TextChanged += (_, _) =>
        {
            SelectFieldButton.IsEnabled = string.IsNullOrWhiteSpace(ValueTextBox.Text);
            SelectedFieldTextBox.IsEnabled = SelectFieldButton.IsEnabled;
        };
        SelectFieldButton.Click += async (_, _) =>
        {
            var picker = new FieldSelectionWindow(new FieldSelectionWindowArgs
            {
                FlowBlock = flowBlock,
                SelectionMode = FieldSelectionMode.Fields,
                AllowedFieldSelectionModes = new[] { FieldSelectionMode.Fields },
                MultiSelect = false,
                IsRequired = true
            });
            if (await picker.ShowDialog<bool>(this) && picker.Result?.SelectedFields.Count == 1)
            {
                _selectedField = picker.Result.SelectedFields[0];
                _required = picker.Result.IsRequired;
                SelectedFieldTextBox.Text = _selectedField.FullyQualifiedName;
            }
        };
        BackButton.Click += (_, _) => Close(false);
        SaveButton.Click += (_, _) =>
        {
            SelectedValue = !string.IsNullOrWhiteSpace(ValueTextBox.Text)
                ? ValueTextBox.Text : _selectedField?.FullyQualifiedName ?? string.Empty;
            Close(true);
        };
    }

    public string SelectedValue { get; private set; } = string.Empty;
    public FieldElement? GetSelectedField() => string.IsNullOrWhiteSpace(ValueTextBox.Text) ? _selectedField : null;
    public bool IsSelectedFieldRequired() => _required;
}
