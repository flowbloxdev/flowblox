using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using FlowBlox.UICore.Utilities;
using NativeProperties = FlowBlox.UICore.Avalonia.Views.PropertyView;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativePropertyChoicesAsync(Action<bool, string> check, string directory)
    {
        var target = new NativePropertyChoiceSettings();
        target.OnAfterLoad();
        using var model = new PropertyViewModel();
        model.Open(target, deepCopy: false);
        var view = new NativeProperties { DataContext = model };
        var dialog = new Window { Width = 720, Height = 360, Content = view, ShowInTaskbar = false };
        try
        {
            dialog.Show(_window);
            await Task.Delay(100);
            var selector = FindNativePropertyEditor<ComboBox>(view, nameof(target.Choice));
            selector.SelectedItem = selector.ItemsSource.Cast<PropertySelectionItem>().Single(item => Equals(item.Value, "two"));
            check(target.Choice == "two" && model.IsDirty,
                "Native selection projects the declared value member instead of replacing it with its display label");
            model.IsDirty = false;
            target.Choices.Add(new DisplayItem { Value = "three", DisplayName = "Third" });
            check(selector.ItemsSource.Cast<PropertySelectionItem>().Count() == 3 && target.Choice == "two" && !model.IsDirty,
                "Observable native choices refresh without a transient null write or dirty state");
            target.Choices.RemoveAt(1);
            check(target.Choice == "two" && selector.SelectedItem == null && !model.IsDirty,
                "Removing a selected offered item preserves its configured value for normal model validation");
            target.Suggest = true;
            target.Publish(nameof(target.Suggest));
            var input = FindNativePropertyEditor<TextBox>(view, nameof(target.Choice));
            input.Text = "custom";
            check(target.Choice == "custom" && model.IsDirty,
                "A dynamic suggestion editor accepts free text through the same validated commit adapter");
            model.IsDirty = false;
            target.Mask = true;
            target.Publish(nameof(target.Mask));
            input = FindNativePropertyEditor<TextBox>(view, nameof(target.Choice));
            check(input.PasswordChar != '\0' && input.Text == "custom" && !model.IsDirty,
                "Dynamic choice masking rebuilds its presentation while preserving the draft and clean state");
            dialog.UpdateLayout();
            await WaitNativePropertyAsync(() => input.Bounds.Height > 0 && input.IsEffectivelyVisible);
            SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-property-choices.png"));
        }
        finally
        {
            dialog.Close();
        }
    }
}
