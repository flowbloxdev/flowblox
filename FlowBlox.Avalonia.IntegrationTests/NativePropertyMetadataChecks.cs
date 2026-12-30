using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.VisualTree;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.UICore.Avalonia.Factory.PropertyView;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using NativeWindow = FlowBlox.UICore.Avalonia.Views.PropertyWindow;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeFieldTypeTabsAsync(Action<bool, string> check, string directory)
    {
        var field = new FieldElement(FieldTypes.Text) { Name = "SyntheticField", UserField = true };
        field.OnAfterLoad();
        var parent = new NativeWindow(new FlowBlox.UICore.Views.PropertyWindowArgs(field));
        NativeWindow? child = null;
        try
        {
            parent.Show(_window);
            await WaitNativePropertyAsync(() => parent.GetVisualDescendants().OfType<PropertyEditorHost>()
                .Any(host => host.Editor.Property.Name == nameof(field.FieldType)));
            var host = parent.GetVisualDescendants().OfType<PropertyEditorHost>().Single(editor => editor.Editor.Property.Name == nameof(field.FieldType));
            InvokeOptionsButton(host.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PropertyAction_Edit"));
            child = await WaitNativeOwnedAsync<NativeWindow>(parent);
            var properties = child.GetVisualDescendants().OfType<FlowBlox.UICore.Avalonia.Views.PropertyView>().First();
            var selector = FindNativePropertyEditor<ComboBox>(properties, nameof(TypeElement.FieldType));
            const string dateGroup = "TypeElement_Groups_DateTime";
            check(!child.ViewModel.VisibleTabs.Any(tab => tab.GroupKey == dateGroup),
                "A text FieldElement opens its native TypeElement editor without a DateTime tab");
            selector.SelectedItem = selector.ItemsSource.Cast<PropertySelectionItem>().Single(item => Equals(item.Value, FieldTypes.DateTime));
            await WaitNativePropertyAsync(() => child.ViewModel.VisibleTabs.Any(tab => tab.GroupKey == dateGroup));
            var tabs = child.GetVisualDescendants().OfType<TabControl>().First();
            tabs.SelectedItem = child.ViewModel.VisibleTabs.Single(tab => tab.GroupKey == dateGroup);
            child.UpdateLayout();
            check(child.GetVisualDescendants().OfType<PropertyEditorHost>().Any(editor => editor.Editor.Property.Name == nameof(TypeElement.DateFormat) && editor.IsEffectivelyVisible),
                "Selecting DateTime creates the native date/time tab and exposes its DateFormat editor");
            SaveNativeOptionsImage(child, Path.Combine(directory, "native-field-datetime-tab.png"));
            tabs.SelectedItem = child.ViewModel.VisibleTabs.First(tab => tab.GroupKey != dateGroup);
            child.UpdateLayout();
            selector = FindNativePropertyEditor<ComboBox>(properties, nameof(TypeElement.FieldType));
            selector.SelectedItem = selector.ItemsSource.Cast<PropertySelectionItem>().Single(item => Equals(item.Value, FieldTypes.Text));
            await WaitNativePropertyAsync(() => !child.ViewModel.VisibleTabs.Any(tab => tab.GroupKey == dateGroup));
            selector.SelectedItem = selector.ItemsSource.Cast<PropertySelectionItem>().Single(item => Equals(item.Value, FieldTypes.DateTime));
            await WaitNativePropertyAsync(() => child.ViewModel.VisibleTabs.Any(tab => tab.GroupKey == dateGroup));
            check(field.FieldType.FieldType == FieldTypes.Text && child.ViewModel.IsDirty,
                "Repeated Text/DateTime transitions update tab visibility while the nested working copy leaves the original field unchanged");
        }
        finally
        {
            child?.Close(false);
            parent.Close(false);
        }
    }
}
