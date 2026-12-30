using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Provider.Project;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Views;
using NativeWindow = FlowBlox.UICore.Avalonia.Views.PropertyWindow;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativePropertyWindowAsync(Action<bool, string> check, string directory)
    {
        var target = new NativePropertySettings();
        target.OnAfterLoad();
        var dialog = new NativeWindow(new PropertyWindowArgs(target, deepCopy: false));
        try
        {
            dialog.Show(_window);
            await WaitNativePropertyAsync(() => dialog.GetVisualDescendants().OfType<ComboBox>().Any());
            dialog.UpdateLayout();
            var selector = FindNativePropertyEditor<ComboBox>(dialog.GetVisualDescendants().OfType<FlowBlox.UICore.Avalonia.Views.PropertyView>().First(), nameof(target.Choice));
            selector.IsDropDownOpen = true;
            await WaitNativePropertyAsync(() => selector.IsDropDownOpen);
            check(selector.IsDropDownOpen && selector.ItemCount > 0,
                "Native PropertyWindow opens its generated enum dropdown with available typed choices");
            SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-property-window-dropdown.png"));
            selector.IsDropDownOpen = false;
            selector.SelectedIndex = 3;
            check(dialog.CanCommit && dialog.ViewModel.IsDirty,
                "Choosing a generated enum enables native PropertyWindow commit actions");
            var split = dialog.GetVisualDescendants().OfType<SplitButton>().First();
            split.Flyout.ShowAt(split);
            await WaitNativePropertyAsync(() => split.Flyout.IsOpen);
            check(split.Flyout.IsOpen && ((MenuFlyout)split.Flyout).ItemsSource.Cast<MenuItem>().Count() == 2,
                "Native PropertyWindow commit dropdown exposes verified and unverified actions");
            split.Flyout.Hide();

            var explanations = dialog.FindControl<Expander>("Explanations");
            explanations.IsExpanded = true;
            await WaitNativePropertyAsync(() => explanations.GetVisualDescendants().OfType<Markdown.Avalonia.MarkdownScrollViewer>().Any());
            var preview = explanations.GetVisualDescendants().OfType<Markdown.Avalonia.MarkdownScrollViewer>().Single();
            var readMore = explanations.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "ReadMoreButton");
            readMore.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var full = (FlowBlox.UICore.Avalonia.Views.DisplayContentView)await WaitForOptionsChildAsync(dialog);
            try
            {
                check(preview.Markdown == "Inline test explanation." && full.Owner == dialog &&
                      full.WindowStartupLocation == WindowStartupLocation.CenterOwner &&
                      full.ContentText.Contains("# Full test explanation", StringComparison.Ordinal) &&
                      !full.ContentText.Contains("$$CONTINUE$$", StringComparison.Ordinal),
                    "Read more keeps the property preview short and opens the complete explanation in an owned dialog");
            }
            finally
            {
                full.Close();
            }
        }
        finally
        {
            dialog.Close();
        }

        var state = FlowBloxServiceLocator.Instance.GetService<IRuntimeStateService>();
        var runtime = new FlowBloxRuntime(FlowBloxProjectManager.Instance.ActiveProject) { Running = true };
        NativeWindow? readOnly = null;
        try
        {
            state.AttachRuntime(runtime);
            await WaitNativePropertyAsync(() => _window.IsProjectEditingReadOnly);
            var collection = new NativePropertyCollectionSettings();
            collection.OnAfterLoad();
            readOnly = new NativeWindow(new PropertyWindowArgs(collection, readOnly: _window.IsProjectEditingReadOnly, deepCopy: false));
            readOnly.Show(_window);
            await WaitNativePropertyAsync(() => readOnly.GetVisualDescendants().OfType<TextBox>().Any());
            readOnly.UpdateLayout();
            var inputs = readOnly.GetVisualDescendants().OfType<TextBox>().Where(input => input.IsEffectivelyVisible).ToArray();
            check(!readOnly.CanCommit && inputs.Length > 0 && inputs.All(input => input.IsReadOnly),
                "A running runtime opens native PropertyWindow with selectable read-only text and disabled commit actions");
            var buttons = readOnly.GetVisualDescendants().OfType<Button>().Where(button => button.Name?.StartsWith("PropertyAction_", StringComparison.Ordinal) == true).ToArray();
            check(buttons.Where(button => button.Name != "PropertyAction_Edit").All(button => !button.IsEffectivelyEnabled),
                "Runtime read-only mode disables generated collection and association mutations while retaining inspection");
            var original = collection.Rows[0].Count;
            var count = readOnly.ViewModel.Editors.First(editor => editor.Property.Name == nameof(collection.Rows))
                .Collection.GetCellEditor(collection.Rows[0], typeof(NativePropertyRow).GetProperty(nameof(NativePropertyRow.Count))!);
            count.Value.Text = "99";
            check(collection.Rows[0].Count == original && !readOnly.ViewModel.IsDirty,
                "Runtime read-only protection also rejects attempted writes through generated cell adapters");
            SaveNativeOptionsImage(readOnly, Path.Combine(directory, "native-property-window-runtime-readonly.png"));
        }
        finally
        {
            readOnly?.Close();
            state.ClearRuntime(runtime);
            runtime.Running = false;
        }
    }
}
