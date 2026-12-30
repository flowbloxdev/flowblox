using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.VisualTree;
using FlowBlox.Core.Extensions;
using FlowBlox.UICore.Avalonia.Factory.PropertyView;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using NativeProperties = FlowBlox.UICore.Avalonia.Views.PropertyView;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativePropertyCollectionsAsync(Action<bool, string> check, string directory)
    {
        var original = new NativePropertyCollectionSettings();
        original.OnAfterLoad();
        using var model = new PropertyViewModel();
        model.Open(original, deepCopy: true);
        var working = (NativePropertyCollectionSettings)model.WorkingCopy;
        var view = new NativeProperties { DataContext = model };
        var dialog = new Window { Width = 1040, Height = 920, Content = view, ShowInTaskbar = false };
        try
        {
            dialog.Show(_window);
            await Task.Delay(150);
            var collection = view.GetVisualDescendants().OfType<CollectionControlFactory>()
                .Single(control => control.ItemsGrid.Name == "Items_Rows");
            check(!ReferenceEquals(working.Rows, original.Rows) && !model.IsDirty && !collection.ItemsGrid.CanUserSortColumns,
                "Native generated grid opens the original deep-copy transaction and preserves movable collection order");

            var association = view.GetVisualDescendants().OfType<AssociationControlFactory>().Single();
            var associationState = model.Tabs.SelectMany(tab => tab.Controls).Single(state => state.PropertyName == nameof(working.LinkedRow));
            associationState.AssociationBeforeLink += (_, args) => args.LinkedObject = working.Rows[1];
            InvokeOptionsButton(association.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PropertyAction_Link"));
            var picker = (FlowBlox.UICore.Avalonia.Views.MultiValueSelectionDialog)await WaitForOptionsChildAsync(dialog);
            check(association.GetVisualDescendants().OfType<Button>().All(button => !button.IsEnabled),
                "An awaited association selection disables sibling actions and prevents reentry");
            picker.FindControl<ComboBox>("ValueSelector").SelectedIndex = 0;
            ClickOptionsButton(picker, "ConfirmButton");
            await WaitNativePropertyAsync(() => ReferenceEquals(working.LinkedRow, working.Rows[1]));
            check(original.LinkedRow == null && model.IsDirty,
                "Native association linking honors AssociationBeforeLink substitution inside the parent's working copy");
            InvokeOptionsButton(association.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PropertyAction_Unlink"));
            check(working.LinkedRow == null, "Native association Unlink clears the property without deleting the offered source item");

            var row = working.Rows[0];
            var count = FindNativeRowEditor<TextBox>(collection, row, nameof(row.Count));
            model.IsDirty = false;
            count.Text = "invalid";
            check(model.HasErrors && row.Count == 7 && !model.IsDirty,
                "A generated numeric cell keeps its invalid draft separate from the model and reports it to the parent");
            collection.ItemsGrid.ScrollIntoView(working.Rows.Last(), collection.ItemsGrid.Columns[0]);
            await Task.Delay(80);
            collection.ItemsGrid.ScrollIntoView(row, collection.ItemsGrid.Columns[0]);
            await Task.Delay(80);
            dialog.UpdateLayout();
            SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-property-grid-scroll.png"));
            count = FindNativeRowEditor<TextBox>(collection, row, nameof(row.Count));
            check(count.Text == "invalid" && model.HasErrors,
                "Scrolling a generated grid away and back retains its invalid cell draft and parent validation state");
            var save = model.SaveAsync();
            var message = await WaitForOptionsChildAsync(dialog);
            ClickOptionsButton(message, "Affirmative");
            check(!await save.WaitAsync(TimeSpan.FromSeconds(5)) && model.HasActiveTransaction && original.Rows[0].Count == 7,
                "Parent Save rejects an invalid cell draft and leaves both the transaction and original row intact");
            count.Text = "12";
            check(row.Count == 12 && !model.HasErrors && model.IsDirty,
                "Correcting a generated cell commits its typed value and marks its parent dirty");
            row.SetPropertySelectedFieldName(nameof(row.Count), "$User::Count");
            var host = collection.GetVisualDescendants().OfType<PropertyEditorHost>()
                .Single(control => ReferenceEquals(control.Editor.Target, row) && control.Editor.Property.Name == nameof(row.Count));
            var unlink = host.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PropertyAction_Unlink");
            check(unlink.IsEffectivelyEnabled && !count.IsVisible,
                "Generated scalar field references replace only the literal cell editor and enable the shared Unlink action");
            InvokeOptionsButton(unlink);
            check(row.GetPropertySelectedFieldName(nameof(row.Count)) == null && count.IsVisible && row.Count == 12,
                "Scalar Unlink restores the configured literal without overwriting its saved numeric value");

            collection.ItemsGrid.SelectedItem = row;
            InvokeOptionsButton(collection.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PropertyAction_MoveDown"));
            check(ReferenceEquals(working.Rows[1], row) && ReferenceEquals(collection.ItemsGrid.SelectedItem, row),
                "Generated grid MoveDown changes collection order while retaining the selected row identity");
            InvokeOptionsButton(collection.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PropertyAction_Create"));
            await WaitNativePropertyAsync(() => working.Rows.Count == 33);
            check(original.Rows.Count == 32 && collection.ItemsGrid.SelectedItem == working.Rows.Last(),
                "Generated grid Create uses the original instance lifecycle and selects a new working-copy row");
            InvokeOptionsButton(collection.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PropertyAction_Delete"));
            await WaitNativePropertyAsync(() => working.Rows.Count == 32);
            check(original.Rows.Count == 32, "Generated grid Delete removes the selected draft row through staged deletion");
            await WaitNativePropertyAsync(() => collection.GetVisualDescendants().OfType<PropertyEditorHost>()
                .Any(host => host.Bounds.Height > 0 && host.IsEffectivelyVisible));
            dialog.UpdateLayout();
            SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-property-grid.png"));
            check(await model.ApplyAsync() && original.Rows[1].Count == 12 && !model.IsDirty && model.HasActiveTransaction,
                "Native parent Apply commits order and cell values, then opens a clean replacement working copy");
            var afterApply = (NativePropertyCollectionSettings)model.WorkingCopy;
            var rowsDescriptor = model.Editors.Single(editor => editor.Property.Name == nameof(original.Rows));
            rowsDescriptor.Collection.GetCellEditor(afterApply.Rows[0], typeof(NativePropertyRow).GetProperty(nameof(row.Count))).Value.Text = "77";
            model.Cancel();
            check(original.Rows[0].Count == 7 && original.Rows[1].Count == 12,
                "Cancelling after Apply discards only subsequent native edits while preserving the previous commit");
        }
        finally
        {
            dialog.Close();
        }
    }

    private async Task CheckNativePropertySplitAsync(Action<bool, string> check, string directory)
    {
        var original = new NativePropertyCollectionSettings();
        original.OnAfterLoad();
        using var model = new PropertyViewModel();
        model.Open(original, deepCopy: true);
        var working = (NativePropertyCollectionSettings)model.WorkingCopy;
        var view = new NativeProperties { DataContext = model };
        var dialog = new Window { Width = 1040, Height = 920, Content = view, ShowInTaskbar = false };
        try
        {
            dialog.Show(_window);
            await Task.Delay(150);
            var split = view.GetVisualDescendants().OfType<ListViewSplitModeFactory>().Single();
            var list = split.GetVisualDescendants().OfType<CollectionControlFactory>().Single();
            split.BringIntoView();
            list.ItemsGrid.SelectedItem = working.Details[0];
            await WaitNativePropertyAsync(() => split.DetailViewModel.HasActiveTransaction
                && split.GetVisualDescendants().OfType<PropertyEditorHost>().Any(host => ReferenceEquals(host.Editor.Target, split.DetailViewModel.WorkingCopy)));
            var detail = (NativePropertyRow)split.DetailViewModel.WorkingCopy;
            var count = FindNativeRowEditor<TextBox>(split, detail, nameof(detail.Count));
            count.Text = "15";
            check(split.HasPendingChanges && working.Details[0].Count == 7 && original.Details[0].Count == 7,
                "Native split selection edits a nested working copy and keeps both its parent row and original unchanged");
            InvokeOptionsButton(split.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "ApplyDetailButton"));
            await WaitNativePropertyAsync(() => working.Details[0].Count == 15 && !split.HasPendingChanges);
            check(original.Details[0].Count == 7 && split.DetailViewModel.HasActiveTransaction,
                "Split Apply merges into the parent transaction and reopens clean details without committing the original");
            detail = (NativePropertyRow)split.DetailViewModel.WorkingCopy;
            await WaitNativePropertyAsync(() => split.GetVisualDescendants().OfType<PropertyEditorHost>().Any(host => ReferenceEquals(host.Editor.Target, detail)));
            count = FindNativeRowEditor<TextBox>(split, detail, nameof(detail.Count));
            count.Text = "16";
            list.ItemsGrid.SelectedItem = working.Details[1];
            var message = await WaitForOptionsChildAsync(dialog);
            ClickOptionsButton(message, "Negative");
            await Task.Delay(40);
            check(ReferenceEquals(list.ItemsGrid.SelectedItem, working.Details[0]) && split.HasPendingChanges && count.Text == "16",
                "Continuing to edit after a split selection change restores its previous selection and pending draft");
            list.ItemsGrid.SelectedItem = working.Details[1];
            message = await WaitForOptionsChildAsync(dialog);
            ClickOptionsButton(message, "Affirmative");
            await WaitNativePropertyAsync(() => split.DetailViewModel.WorkingCopy is NativePropertyRow next && next.Name == working.Details[1].Name);
            check(working.Details[0].Count == 15 && !split.HasPendingChanges,
                "Confirmed split discard drops only the uncommitted detail draft before opening another row");
            await WaitNativePropertyAsync(() => split.GetVisualDescendants().OfType<PropertyEditorHost>()
                .Any(host => ReferenceEquals(host.Editor.Target, split.DetailViewModel.WorkingCopy) && host.Bounds.Height > 0 && host.IsEffectivelyVisible));
            dialog.UpdateLayout();
            SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-property-split.png"));
            check(await model.ApplyAsync() && original.Details[0].Count == 15,
                "Parent Apply closes the active nested transaction and commits previously applied split edits");
            model.Cancel();
        }
        finally
        {
            dialog.Close();
        }
    }

    private static T FindNativeRowEditor<T>(Control scope, object target, string propertyName) where T : Control =>
        scope.GetVisualDescendants().OfType<PropertyEditorHost>()
            .Single(host => host.IsEffectivelyVisible && ReferenceEquals(host.Editor.Target, target) && host.Editor.Property.Name == propertyName)
            .GetVisualDescendants().OfType<T>().First();

    private static async Task WaitNativePropertyAsync(Func<bool> completed)
    {
        for (var attempt = 0; attempt < 80; attempt++)
        {
            if (completed())
                return;
            await Task.Delay(25);
        }
        throw new TimeoutException("The native property workflow did not reach its expected state.");
    }
}
