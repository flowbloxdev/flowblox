using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.VisualTree;
using FlowBlox.AvaloniaDesktop.Providers;
using FlowBlox.Core.Constants;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.IO;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util;
using FlowBlox.UICore.Avalonia.Factory.PropertyView;
using FlowBlox.UICore.Avalonia.Views;
using NativeWindow = FlowBlox.UICore.Avalonia.Views.PropertyWindow;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeTableMappingDeletionAsync(Action<bool, string> check, string directory)
    {
        var registry = FlowBloxProjectManager.Instance.ActiveProject.FlowBloxRegistry;
        var reader = registry.CreateFlowBlockUnregistered<TableReaderFlowBlock>();
        registry.PostProcessFlowBlockCreated(reader);
        registry.Register(reader);
        var save = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PropertyWindowSaveButtonSelection);
        var previousSave = save.PersistentValue;
        NativeWindow? dialog = null;
        try
        {
            // This workflow exercises mapping transactions; it does not configure a runnable table source.
            save.PersistentValue = "SaveWithoutVerification";
            dialog = new NativeWindow(new FlowBlox.UICore.Views.PropertyWindowArgs(reader));
            dialog.Show(_window);
            var grid = await WaitNativeMappingGridAsync(dialog);
            for (var index = 0; index < 2; index++)
            {
                InvokeOptionsButton(grid.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PropertyAction_Create"));
                var copy = (TableReaderFlowBlock)dialog.ViewModel.WorkingCopy;
                await WaitNativePropertyAsync(() => copy.MappingEntries.Count == index + 1);
                var row = copy.MappingEntries[index];
                await WaitNativePropertyAsync(() => grid.GetVisualDescendants().OfType<PropertyEditorHost>()
                    .Any(host => host.IsEffectivelyVisible && ReferenceEquals(host.Editor.Target, row)));
                FindNativeRowEditor<TextBox>(grid, row, nameof(row.ColumnName)).Text = "Column" + index;
                var create = FindNativeRowEditor<AssociationCellButton>(grid, row, nameof(row.Field));
                dialog.UpdateLayout();
                await WaitNativePropertyAsync(() => create.GetVisualDescendants().OfType<Button>().Any(button => button.Bounds.Height > 0));
                InvokeOptionsButton(create.GetVisualDescendants().OfType<Button>().Single());
                var fieldDialog = await WaitNativeOwnedAsync<NativeWindow>(dialog);
                try
                {
                    var field = (FieldElement)fieldDialog.ViewModel.WorkingCopy;
                    check(field.Name == "Field" + index && ReferenceEquals(field.Source, copy),
                        "Mapping field creation derives Field" + index + " from its owning TableReader context");
                    ClickNativeSave(fieldDialog);
                    await WaitNativePropertyAsync(() => !fieldDialog.IsVisible && row.Field != null);
                }
                finally
                {
                    if (fieldDialog.IsVisible)
                        fieldDialog.Close(false);
                }
                var edit = FindNativeRowEditor<AssociationCellButton>(grid, row, nameof(row.Field));
                check(edit.GetVisualDescendants().OfType<Button>().Single().Classes.Contains("edit"),
                    "Saving Field" + index + " changes the same mapping-cell action from Create to Edit");
            }
            dialog.UpdateLayout();
            SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-table-reader-created-fields.png"));
            ClickNativeSave(dialog);
            await WaitNativePropertyAsync(() => !dialog.IsVisible);
            dialog = null;
            check(reader.MappingEntries.Count == 2 && reader.Fields.Select(field => field.Name).SequenceEqual(new[] { "Field0", "Field1" }),
                "Saving the native TableReader commits both created mapping fields with their owner-local names");

            var writer = registry.CreateFlowBlockUnregistered<TableWriterFlowBlock>();
            writer.TableColumnDefinitions.Add(new TableColumnDefinition { ColumnName = "First", Field = reader.Fields[0] });
            writer.TableColumnDefinitions.Add(new TableColumnDefinition { ColumnName = "Second", Field = reader.Fields[1] });
            registry.PostProcessFlowBlockCreated(writer);
            registry.Register(writer);
            var firstField = reader.Fields[0];
            var secondField = reader.Fields[1];
            dialog = new NativeWindow(new FlowBlox.UICore.Views.PropertyWindowArgs(reader));
            dialog.Show(_window);
            grid = await WaitNativeMappingGridAsync(dialog);
            var working = (TableReaderFlowBlock)dialog.ViewModel.WorkingCopy;
            grid.ItemsGrid.SelectedItem = working.MappingEntries[0];
            InvokeOptionsButton(grid.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PropertyAction_Delete"));
            var confirmation = await WaitNativeOwnedAsync<DeletionConfirmationWindow>(dialog);
            check(confirmation.ViewModel.RootTargets.Any(root => root.ObjectName.Contains(writer.Name, StringComparison.Ordinal)),
                "Removing a reader mapping row opens native deletion confirmation with its affected TableWriter reference");
            SaveNativeOptionsImage(confirmation, Path.Combine(directory, "native-table-mapping-deletion-review.png"));
            InvokeOptionsButton(confirmation.FindControl<Button>("BackButton"));
            await WaitNativePropertyAsync(() => !confirmation.IsVisible);
            check(working.MappingEntries.Count == 2 && ReferenceEquals(writer.TableColumnDefinitions[0].Field, firstField),
                "Cancelling mapping deletion preserves its row, field and external writer reference");
            InvokeOptionsButton(grid.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PropertyAction_Delete"));
            confirmation = await WaitNativeOwnedAsync<DeletionConfirmationWindow>(dialog);
            InvokeOptionsButton(confirmation.FindControl<Button>("DeleteButton"));
            await WaitNativePropertyAsync(() => working.MappingEntries.Count == 1);
            ClickNativeSave(dialog);
            await WaitNativePropertyAsync(() => !dialog.IsVisible);
            dialog = null;
            check(reader.MappingEntries.Count == 1 && !registry.GetManagedObjects<FieldElement>().Contains(firstField)
                  && writer.TableColumnDefinitions[0].Field == null,
                "Confirmed mapping deletion and parent Save remove the owned field and clear the affected writer mapping");

            _window.UpdateUI();
            _window.ActivatePanel(ProjectPanelView);
            var graph = ProjectPanelView.GraphControl.ViewModel;
            await WaitNativePropertyAsync(() => graph.Nodes.Any(node => ReferenceEquals(node.InternalFlowBlock, reader)));
            graph.SelectNode(graph.Nodes.Single(node => ReferenceEquals(node.InternalFlowBlock, reader)), false, false);
            graph.DeleteSelectionCommand.Execute(null);
            confirmation = await WaitNativeOwnedAsync<DeletionConfirmationWindow>(_window);
            check(confirmation.ViewModel.RootTargets.Any(root => root.ObjectName.Contains(writer.Name, StringComparison.Ordinal)),
                "Deleting the TableReader FlowBlock reviews the remaining owned field's writer dependency");
            InvokeOptionsButton(confirmation.FindControl<Button>("DeleteButton"));
            await WaitNativePropertyAsync(() => !registry.GetFlowBlocks().Contains(reader));
            check(!registry.GetManagedObjects<FieldElement>().Contains(secondField) && writer.TableColumnDefinitions[1].Field == null,
                "Confirmed FlowBlock deletion removes its remaining owned field and clears the second writer reference");
            FlowBloxServiceLocator.Instance.GetService<FlowBloxProjectComponentProvider>().GetCurrentChangelist().Undo();
            check(registry.GetFlowBlocks().Contains(reader) && writer.TableColumnDefinitions[1].Field != null,
                "Undo restores the deleted reader and its external writer reference through the original deletion action");
        }
        finally
        {
            dialog?.Close(false);
            save.PersistentValue = previousSave;
        }
    }

    private static async Task<CollectionControlFactory> WaitNativeMappingGridAsync(NativeWindow window)
    {
        await WaitNativePropertyAsync(() => window.ViewModel.VisibleTabs.Any(tab => tab.GroupKey == "TableReaderFlowBlock_Groups_FieldColumnMapping"));
        window.ViewModel.SelectedTab = window.ViewModel.VisibleTabs.Single(tab => tab.GroupKey == "TableReaderFlowBlock_Groups_FieldColumnMapping");
        window.UpdateLayout();
        await WaitNativePropertyAsync(() => window.GetVisualDescendants().OfType<CollectionControlFactory>()
            .Any(grid => grid.ItemsGrid.Name == "Items_MappingEntries" && grid.IsEffectivelyVisible && grid.Bounds.Height > 0));
        return window.GetVisualDescendants().OfType<CollectionControlFactory>()
            .Single(grid => grid.ItemsGrid.Name == "Items_MappingEntries" && grid.IsEffectivelyVisible);
    }
}
