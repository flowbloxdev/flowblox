using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.FlowBlocks.TextOperations;
using FlowBlox.Core.Models.Testing;
using FlowBlox.Core.Provider.Project;
using FlowBlox.UICore.Shared.Interfaces;
using Native = FlowBlox.UICore.Avalonia.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeTestDefinitionAsync(Action<bool, string> check, string directory)
    {
        var registry = FlowBloxProjectManager.Instance.ActiveProject.FlowBloxRegistry;
        var source = new FormatFlowBlock { Name = "SyntheticTestEditor", FormatExpression = "Synthetic result" };
        source.ReferencedFlowBlocks.Add(registry.GetStartFlowBlock());
        registry.PostProcessFlowBlockCreated(source);
        registry.Register(source);
        var definition = CreateNativeTestDefinition(registry, source, "Original test", "Synthetic result");
        source.TestDefinitions.Add(definition);
        CaptureTestDefinitionBaseline(definition, source, directory);
        var dialogs = FlowBloxServiceLocator.Instance.GetService<IPropertyObjectDialogs>();
        var completion = dialogs.EditAsync(definition, source, readOnly: false, isNew: false);
        var window = (Native.TestDefinitionView)await WaitForOptionsChildAsync(_window);
        try
        {
            await WaitNativePropertyAsync(() => window.GetVisualDescendants().OfType<Border>().Any(border => border.Classes.Contains("test-dataset-row")));
            check(window.Owner == _window && !window.FindControl<Button>("ApplyButton").IsEffectivelyEnabled &&
                  window.ViewModel.SortedEntries.Any(entry => entry.UIIsTargetFlowBlock),
                "The production test-definition route opens the native owned editor with a clean synchronized working copy");
            var entry = window.ViewModel.SortedEntries.Single(item => item.UIIsTargetFlowBlock);
            var row = window.GetVisualDescendants().OfType<Border>().Single(border => ReferenceEquals(border.DataContext, entry) && border.Classes.Contains("test-dataset-row"));
            entry.UIHasFlowBlockValidationErrors = true;
            await Task.Delay(50);
            check(row.Padding == new Thickness(3) && row.BorderThickness == new Thickness(1.5) && row.CornerRadius == new CornerRadius(5) &&
                  ((ISolidColorBrush)row.BorderBrush).Color == Color.Parse("#FFD05A5A") && !window.ViewModel.IsDirty,
                "Test rows retain the original validation border and spacing; presentation status does not dirty the definition");
            entry.UIHasFlowBlockValidationErrors = false;
            window.FindControl<TextBox>("NameEditor").Text = "Discard this edit";
            await WaitNativePropertyAsync(() => window.ViewModel.IsDirty);
            SaveNativeOptionsImage(window, Path.Combine(directory, "native-test-definition.png"));
            ClickOptionsButton(window, "BackButton");
            check(!await completion && definition.Name == "Original test",
                "Native test-definition Back discards its working copy without modifying the registered definition");

            completion = dialogs.EditAsync(definition, source, readOnly: false, isNew: false);
            window = (Native.TestDefinitionView)await WaitForOptionsChildAsync(_window);
            window.FindControl<TextBox>("NameEditor").Text = "Applied test";
            await WaitNativePropertyAsync(() => window.ViewModel.CanApply);
            ClickOptionsButton(window, "ApplyButton");
            await WaitNativePropertyAsync(() => definition.Name == "Applied test" && !window.ViewModel.IsDirty);
            check(window.IsVisible, "Test-definition Apply commits and reopens a clean transaction while keeping the window open");
            window.FindControl<TextBox>("NameEditor").Text = "Saved test";
            await WaitNativePropertyAsync(() => window.ViewModel.CanApply);
            ClickOptionsButton(window, "SaveButton");
            check(await completion && definition.Name == "Saved test", "Test-definition Save commits and closes through the original transaction lifecycle");
        }
        finally
        {
            if (window.IsVisible)
                window.Close(false);
        }

        completion = dialogs.EditAsync(definition, source, readOnly: false, isNew: false);
        window = (Native.TestDefinitionView)await WaitForOptionsChildAsync(_window);
        try
        {
            window.FindControl<TabControl>("ResultTabs").SelectedIndex = 0;
            await WaitNativePropertyAsync(() => window.ViewModel.SelectedConfiguration != null &&
                window.FindControl<DataGrid>("ExpectationsGrid").IsEffectivelyVisible);
            var configuration = window.ViewModel.SelectedConfiguration;
            var count = configuration.ExpectationConditions.Count;
            await Task.Delay(100);
            window.UpdateLayout();
            SaveNativeOptionsImage(window, Path.Combine(directory, "native-test-definition-expectations.png"));
            InvokeOptionsButton(window.FindControl<Button>("AddExpectationButton"));
            await WaitNativePropertyAsync(() => configuration.ExpectationConditions.Count == count + 1);
            check(configuration.ExpectationConditions.Count == count + 1 && window.FindControl<Button>("DeleteExpectationButton").IsEffectivelyEnabled,
                "Selecting a field enables expectation actions and adding a condition immediately enables Delete");
            window.ViewModel.SelectedExpectation.Value = "Synthetic result";
            var observedExecutionGuard = false;
            window.ViewModel.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(window.ViewModel.IsExecuting) && window.ViewModel.IsExecuting)
                {
                    observedExecutionGuard = !window.FindControl<StackPanel>("DatasetSurface").IsEffectivelyEnabled &&
                        !window.FindControl<Button>("ExecuteButton").IsEffectivelyEnabled;
                }
            };
            InvokeOptionsButton(window.FindControl<Button>("ExecuteButton"));
            await WaitNativePropertyAsync(() => observedExecutionGuard);
            check(observedExecutionGuard,
                "Running a test protects its configuration and blocks reentry while the real Core test executor is active");
            for (var attempt = 0; attempt < 100 && (window.ViewModel.IsExecuting || !window.FindControl<Button>("ExecuteButton").IsEffectivelyEnabled || window.ViewModel.TestResults.Count == 0 || window.ViewModel.RuntimeLogs.Count == 0); attempt++)
                await Task.Delay(50);
            check(!window.ViewModel.IsExecuting && window.ViewModel.TestResults.Count == 1 &&
                  window.ViewModel.TestResults.Single().FieldValueMappings.Single().Value == "Synthetic result" &&
                  window.ViewModel.RuntimeLogs.Count > 0 && window.FindControl<Button>("ExecuteButton").IsEffectivelyEnabled,
                "The real test runtime publishes result values and logs through UI dispatch and restores execution availability");
            window.FindControl<TabControl>("ResultTabs").SelectedIndex = 2;
            await Task.Delay(100);
            SaveNativeOptionsImage(window, Path.Combine(directory, "native-test-definition-results.png"));
            ClickOptionsButton(window, "BackButton");
            await completion;
        }
        finally
        {
            if (window.IsVisible)
                window.Close(false);
        }

        completion = dialogs.EditAsync(definition, source, readOnly: true, isNew: false);
        window = (Native.TestDefinitionView)await WaitForOptionsChildAsync(_window);
        try
        {
            var count = window.ViewModel.SelectedConfiguration.ExpectationConditions.Count;
            window.ViewModel.AddExpectationCommand.Execute(null);
            check(!window.FindControl<StackPanel>("DatasetSurface").IsEffectivelyEnabled &&
                  !window.FindControl<Button>("ExecuteButton").IsEffectivelyEnabled && !window.ViewModel.CanApply &&
                  window.ViewModel.SelectedConfiguration.ExpectationConditions.Count == count,
                "Read-only test definitions block row editing, execution and direct mutation commands");
            ClickOptionsButton(window, "BackButton");
            await completion;
        }
        finally
        {
            if (window.IsVisible)
                window.Close(false);
        }
    }

    private void CaptureTestDefinitionBaseline(FlowBloxTestDefinition definition, FormatFlowBlock source, string directory)
    {
        var legacy = new FlowBlox.UICore.Views.TestDefinitionView(definition, source);
        Exception failure = null;
        legacy.ContentRendered += (_, _) =>
        {
            try
            {
                SaveMenuImage(directory, legacy, "wpf-test-definition-baseline.png");
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            finally
            {
                legacy.Close();
            }
        };
        FlowBlox.AvaloniaDesktop.Interop.Wpf.WpfDialogHost.ShowDialog(legacy, _window);
        if (failure != null)
            throw failure;
    }
}
