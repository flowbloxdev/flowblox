using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Models.FieldSelection;
using NativePicker = FlowBlox.UICore.Avalonia.Views.FieldSelectionWindow;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeFieldPickerAsync(Action<bool, string> check, string directory)
    {
        var field = new FieldElement(FieldTypes.Text) { Name = "SyntheticPickerField", UserField = true };
        field.OnAfterLoad();
        var picker = new NativePicker(new FieldSelectionWindowArgs
        {
            AllowedFieldSelectionModes = new[] { FieldSelectionMode.Fields },
            FieldElements = new[] { field },
            MultiSelect = false,
            IsRequired = true
        });
        try
        {
            picker.Show(_window);
            picker.UpdateLayout();
            check(!picker.FindControl<Button>("ConfirmButton").IsEffectivelyEnabled,
                "Native FieldSelection rejects confirmation before a field is selected");
            var tab = picker.FindControl<TabControl>("Modes").Items.Cast<TabItem>().Single();
            var grid = (DataGrid)tab.Content;
            grid.SelectedItem = grid.ItemsSource.Cast<object>().Single();
            picker.FindControl<ToggleSwitch>("RequiredToggle").IsChecked = false;
            picker.UpdateLayout();
            SaveNativeOptionsImage(picker, Path.Combine(directory, "native-field-selection.png"));
            InvokeOptionsButton(picker.FindControl<Button>("ConfirmButton"));
            check(picker.Result?.SelectedFields.Single() == field && !picker.Result.IsRequired,
                "Native FieldSelection returns the original field identity and its chosen required state");
        }
        finally
        {
            if (picker.IsVisible)
                picker.Close(false);
        }
    }
}
