using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.VisualTree;
using FlowBlox.Core.Models.FlowBlocks.IO;
using FlowBlox.Core.Models.FlowBlocks.TextOperations;
using FlowBlox.Core.Provider.Project;
using FlowBlox.UICore.Avalonia.Factory.PropertyView;
using NativeWindow = FlowBlox.UICore.Avalonia.Views.PropertyWindow;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeReferencedFieldNamesAsync(Action<bool, string> check)
    {
        var registry = FlowBloxProjectManager.Instance.ActiveProject.FlowBloxRegistry;
        var source = registry.CreateFlowBlockUnregistered<FormatFlowBlock>();
        source.Name = source.NamePrefix + "ZipCode";
        registry.PostProcessFlowBlockCreated(source);
        registry.Register(source);
        var mapping = new TableSelectorMappingEntry { ColumnName = "Postal", Field = source.ResultField };
        var dialog = new NativeWindow(new FlowBlox.UICore.Views.PropertyWindowArgs(mapping, parent: source, deepCopy: false));
        try
        {
            dialog.Show(_window);
            await WaitNativePropertyAsync(() => dialog.GetVisualDescendants().OfType<AssociationControlFactory>().Any());
            var display = dialog.GetVisualDescendants().OfType<AssociationControlFactory>().First()
                .GetVisualDescendants().OfType<TextBox>().Single();
            source.Name = source.NamePrefix + "Town";
            await WaitNativePropertyAsync(() => display.Text == source.ResultField.ToString());
            check(source.ResultField.Name == "Town" && display.Text.Contains("::Town", StringComparison.Ordinal) && !dialog.ViewModel.IsDirty,
                "Renaming a single-result FlowBlock refreshes its derived field name in an open native association without reporting a user edit");
            source.ResultField.Name = "Manual";
            source.Name = source.NamePrefix + "City";
            await WaitNativePropertyAsync(() => display.Text == source.ResultField.ToString());
            check(source.ResultField.Name == "Manual" && display.Text.Contains(source.Name, StringComparison.Ordinal) && display.Text.Contains("::Manual", StringComparison.Ordinal),
                "Renaming a FlowBlock preserves an explicitly named field while refreshing its displayed source prefix");
        }
        finally
        {
            dialog.Close(false);
        }
    }
}
