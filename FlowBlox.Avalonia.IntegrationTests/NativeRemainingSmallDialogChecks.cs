using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.VisualTree;
using FlowBlox.AIAssistant.Models;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.Core.Models.FlowBlocks.TextOperations;
using FlowBlox.Core.Provider.Project;
using FlowBlox.UICore.Shared.Interfaces;
using Newtonsoft.Json.Linq;
using Native = FlowBlox.UICore.Avalonia.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeInsightAsync(Action<bool, string> check, string directory)
    {
        var source = new FormatFlowBlock { Name = "SyntheticInsight" };
        var field = new FieldElement(source) { Name = "Content" };
        var before = new FlowBlockOutDataset
        {
            FieldValueMappings = [new FlowBlockOutDatasetFieldValueMapping { Field = field, Value = "first\r\nline" }]
        };
        var current = new FlowBlockOutDataset
        {
            FieldValueMappings = [new FlowBlockOutDatasetFieldValueMapping { Field = field, Value = "second" }]
        };
        var dialog = new Native.InsightWindow([before, current], current);
        try
        {
            dialog.Show(_window);
            dialog.UpdateLayout();
            await Task.Delay(50);
            var grid = dialog.FindControl<DataGrid>("ResultsGrid");
            var column = (DataGridTextColumn)grid.Columns[1];
            var binding = (Binding)column.Binding;
            check(grid.IsReadOnly && grid.Columns.Count == 2 &&
                  Equals(binding.Converter.Convert(before, typeof(string), null, System.Globalization.CultureInfo.InvariantCulture), "first line") &&
                  dialog.ViewModel.CurrentDatasetIndex == 1,
                "Native dataset inspection preserves generated columns, single-line values and the current dataset without permitting edits");
            SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-insight.png"));
        }
        finally
        {
            dialog.Close(false);
        }
    }

    private async Task CheckNativeGenerationAsync(Action<bool, string> check, string directory)
    {
        InitializeNativeHostedProject(directory);
        var registry = FlowBloxProjectManager.Instance.ActiveProject.FlowBloxRegistry;
        var source = new FormatFlowBlock { Name = "SyntheticGeneration", FormatExpression = "Synthetic result" };
        source.ReferencedFlowBlocks.Add(registry.GetStartFlowBlock());
        registry.PostProcessFlowBlockCreated(source);
        registry.Register(source);
        source.TestDefinitions.Add(CreateNativeTestDefinition(registry, source, "Native generation", "Synthetic result"));
        FlowBlox.UICore.Models.RuntimeLog opened = null;
        var dialog = new Native.GenerationView(source, log => opened = log);
        try
        {
            dialog.Show(_window);
            await WaitNativePropertyAsync(() => dialog.ViewModel.RuntimeLogs.Any(log => log.LogLevel == FlowBloxLogLevel.Success));
            var selected = dialog.ViewModel.RuntimeLogs.First(log => log.LogLevel == FlowBloxLogLevel.Success);
            dialog.FindControl<DataGrid>("Logs").SelectedItem = selected;
            dialog.FindControl<MenuItem>("OpenInEditorItem").RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
            check(ReferenceEquals(opened, selected) && dialog.ViewModel.RuntimeLogs.All(log => log.LogLevel != FlowBloxLogLevel.Error),
                "Native generation executes the existing Core test pipeline, receives its background success log and opens the selected log through the editor boundary");
            dialog.UpdateLayout();
            SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-generation.png"));
        }
        finally
        {
            dialog.Close(false);
        }
    }

    private async Task CheckNativeExecutionApprovalAsync(Action<bool, string> check, string directory)
    {
        var service = FlowBloxServiceLocator.Instance.GetService<IAssistantDesktopServices>();
        var dialog = new Native.ExternalProjectExecutionConfirmationWindow(string.Empty, "Synthetic local execution",
            new Dictionary<string, string> { ["Names"] = "Ada\nGrace" });
        var completion = dialog.ShowDialog<bool>(_window);
        await WaitNativeOwnedAsync<Native.ExternalProjectExecutionConfirmationWindow>(_window);
        dialog.GetVisualDescendants().OfType<Expander>().Single().IsExpanded = true;
        dialog.UpdateLayout();
        var parameters = dialog.FindControl<DataGrid>("InputParametersGrid");
        var inspect = parameters.GetVisualDescendants().OfType<Button>()
            .First(button => button.DataContext is KeyValuePair<string, string>);
        InvokeOptionsButton(inspect);
        var content = await WaitNativeOwnedAsync<Native.DisplayContentView>(dialog);
        check(content.ViewModel.IsReadOnly && content.ContentText == "Ada\nGrace" && IsNativeCentered(content, dialog),
            "Native assistant execution approval opens parameter inspection read-only and centered on its immediate owner");
        InvokeOptionsButton(content.FindControl<Button>("BackButton"));
        await Task.Delay(30);
        SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-execution-approval.png"));
        InvokeOptionsButton(dialog.FindControl<Button>("AlwaysAllowButton"));
        check(await completion && dialog.RememberProjectApproval,
            "Native assistant approval returns persistent approval only when explicitly selected");

        var remoteRequest = new ToolRequest { Arguments = new JObject { ["projectSpaceGuid"] = "synthetic-project" } };
        var remoteCompletion = service.ConfirmProjectExecutionAsync(string.Empty, "Synthetic remote execution", remoteRequest);
        var remote = await WaitNativeOwnedAsync<Native.ExternalProjectExecutionConfirmationWindow>(_window);
        check(!remote.FindControl<Button>("AlwaysAllowButton").IsVisible,
            "Project Space execution approval omits persistent approval under the existing policy");
        InvokeOptionsButton(remote.FindControl<Button>("AllowOnceButton"));
        check(await remoteCompletion && !remoteRequest.RememberProjectApproval,
            "Allow once returns approval without promoting it to a remembered project permission");
    }
}
