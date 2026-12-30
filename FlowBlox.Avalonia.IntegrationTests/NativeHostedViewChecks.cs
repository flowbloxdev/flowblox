using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Avalonia.Input.Platform;
using Dock.Model.Core;
using FlowBlox.AppWindow.Contents;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.UICore.Avalonia.ViewModels;
using NativeProblems = FlowBlox.UICore.Avalonia.Views.ProblemsViewControl;
using NativeTraceWindow = FlowBlox.UICore.Avalonia.Views.ProblemTraceWindow;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private void InitializeNativeHostedProject(string directory)
    {
        FlowBlox.Core.Provider.Project.FlowBloxProjectManager.Instance.ActiveProject =
            new FlowBlox.Core.Models.Project.FlowBloxProject { ProjectName = "Native hosted views" };
        _window.SetProjectFile(Path.Combine(directory, "native-hosted.fbprj"));
        var registry = FlowBlox.Core.Provider.Project.FlowBloxProjectManager.Instance.ActiveProject.FlowBloxRegistry;
        registry.Register(registry.CreateFlowBlockUnregistered<FlowBlox.Core.Models.FlowBlocks.SequenceFlow.StartFlowBlock>());
        _window.AfterProjectFullyInitialized();
        _window.UpdateUI();
    }

    private async Task CheckNativeProblemsAsync(Action<bool, string> check, string directory)
    {
        var panel = _window.Panels().OfType<ProblemsView>().Single();
        var view = await ActivateNativePanelAsync<NativeProblems>(panel);
        var model = view.ViewModel;
        var trace = new ProblemTrace
        {
            Name = "Synthetic failure",
            Criticality = "Error",
            Message = "Synthetic execution failed.",
            Exception = new InvalidOperationException("Synthetic details")
        };
        trace.FieldValues.Add(new FieldValue("Input", "first", "first", 1));
        trace.FieldValues.Add(new FieldValue("Output", "second", "second", 2));
        await Task.Run(() => panel.Append(trace));
        await Task.Delay(75);
        check(model.ProblemTraces.Count(row => ReferenceEquals(row.ProblemTrace, trace)) == 1 && model.HasProblemTraces &&
              model.ClearProblemTracesCommand.CanExecute(null),
            "Native Problems accepts a background report and enables clearing without a WPF host");

        var list = view.FindControl<DataGrid>("ProblemTraceList");
        list.SelectedItem = model.ProblemTraces.Single(row => ReferenceEquals(row.ProblemTrace, trace));
        check(model.OpenProblemTraceCommand.CanExecute(null),
            "Selecting a problem enables its existing details command");
        list.ContextMenu.Open(list);
        await Task.Delay(50);
        var open = (MenuItem)list.ContextMenu.Items[0];
        check(ReferenceEquals(open.Command, model.OpenProblemTraceCommand),
            "Native Problems popup resolves the shared selection command");
        list.ContextMenu.Close();
        model.OpenProblemTraceCommand.Execute(null);
        var details = (NativeTraceWindow)await WaitForOptionsChildAsync(_window);
        var detailsModel = (ProblemTraceDetailsViewModel)details.DataContext;
        check(ReferenceEquals(detailsModel.Trace, trace) && detailsModel.HasException &&
              ReferenceEquals(detailsModel.Fields[0], trace.FieldValues[1]),
            "Problem details preserve the report and sort recorded field values by descending execution index");
        SaveNativeOptionsImage(details, Path.Combine(directory, "native-problem-details.png"));
        ClickOptionsButton(details, "BackButton");
        await Task.Delay(75);

        var dockable = _window.WorkspaceFactory.GetDockable<IDockable>(nameof(ProblemsView));
        _window.WorkspaceFactory.HideDockable(dockable);
        _window.ActivatePanel(panel);
        await Task.Delay(100);
        check(!panel.IsDisposed && panel.GetVisualParent() != null && model.ProblemTraces.Any(row => ReferenceEquals(row.ProblemTrace, trace)),
            "Hiding and restoring native Problems preserves its live content and reports");
        SaveNativeControlImage(view, Path.Combine(directory, "native-problems.png"));
        model.ClearProblemTracesCommand.Execute(null);
        check(!model.HasProblemTraces && model.SelectedProblemTrace == null &&
              !model.OpenProblemTraceCommand.CanExecute(null) && !model.ClearProblemTracesCommand.CanExecute(null),
            "Clearing problem reports restores empty state and disables selection actions");
    }

    private static void SaveNativeControlImage(Control control, string path)
    {
        using var bitmap = new RenderTargetBitmap(PixelSize.FromSize(control.Bounds.Size, 1), new Vector(96, 96));
        bitmap.Render(control);
        bitmap.Save(path, PngBitmapEncoderOptions.Default);
    }

    private async Task CheckNativeFieldsAsync(Action<bool, string> check, string directory, bool verifyClipboard = false)
    {
        var project = FlowBlox.Core.Provider.Project.FlowBloxProjectManager.Instance.ActiveProject;
        var alpha = project.FlowBloxRegistry.CreateUserField(FlowBlox.Core.Enums.UserFieldTypes.Input, fieldName: "Alpha");
        alpha.StringValue = "First\r\nSecond";
        var beta = project.FlowBloxRegistry.CreateUserField(FlowBlox.Core.Enums.UserFieldTypes.Memory, fieldName: "Beta");
        beta.StringValue = "secret";
        beta.IsPassword = true;
        var panel = _window.Panels().OfType<FieldView>().Single();
        panel.AfterProjectFullyInitialized();
        var view = await ActivateNativePanelAsync<FlowBlox.UICore.Avalonia.Views.FieldViewControl>(panel);
        var model = view.ViewModel;
        var grid = view.FindControl<DataGrid>("FieldListView");
        var filter = view.FindControl<TextBox>("FilterTextBox");
        filter.Text = "aLPHa";
        check(model.Fields.Count == 1 && ReferenceEquals(model.Fields[0].FieldElement, alpha),
            "Native field filtering keeps the original field identity and ignores name casing");
        var runtime = new FlowBloxRuntime(project);
        await Task.Run(() => alpha.SetValueWithoutEvaluation(runtime, "Updated\r\nValue"));
        await Task.Delay(75);
        model.IsSingleLineFieldValues = true;
        check(model.Fields[0].FieldValue == "Updated Value",
            "Background field changes reach the shared presentation model with single-line normalization");
        model.IsSingleLineFieldValues = false;
        check(model.Fields[0].FieldValue == alpha.StringValue,
            "The native field presentation toggle restores the original multiline value");
        filter.Text = string.Empty;
        check(model.Fields.Single(row => ReferenceEquals(row.FieldElement, beta)).ShortenedText != beta.StringValue,
            "Native field rows preserve password masking");
        model.ShowFlowBlock = true;
        await Task.Delay(50);
        check(grid.Columns[2].IsVisible, "Field source-column toggle updates native grid visibility");
        model.ShowFlowBlock = false;
        await Task.Delay(50);
        check(!grid.Columns[2].IsVisible, "Disabling the field source column hides its native grid column");
        var alphaRow = model.Fields.Single(row => ReferenceEquals(row.FieldElement, alpha));
        grid.SelectedItem = alphaRow;
        await Task.Delay(50);
        check(model.CopyCommand.CanExecute(null) && model.OpenFieldValueCommand.CanExecute(null),
            $"Selecting one native field enables copy and opening its value (selected={grid.SelectedItems.Count}, auto={alphaRow.IsAutoSelected})");

        if (verifyClipboard)
        {
            var previousClipboard = await ReadNativeClipboardTextAsync();
            try
            {
                model.CopyCommand.Execute(null);
                var expected = alpha.StringValue + Environment.NewLine;
                string copied = null;
                for (var attempt = 0; attempt < 30 && copied != expected; attempt++)
                {
                    await Task.Delay(25);
                    copied = await ReadNativeClipboardTextAsync();
                }
                check(copied == expected, "Field Copy writes the unshortened selected value through the native clipboard");
            }
            finally
            {
                if (previousClipboard != null)
                    await _window.Clipboard.SetTextAsync(previousClipboard);
                else
                    await _window.Clipboard.ClearAsync();
            }
        }

        SaveNativeControlImage(view, Path.Combine(directory, "native-fields.png"));
        filter.Text = "no-such-field";
        check(model.Fields.Count == 0 && !model.CopyCommand.CanExecute(null) && !model.OpenFieldValueCommand.CanExecute(null),
            "Filtering out the selected field clears native selection and disables field actions");
        filter.Text = string.Empty;
    }

    private async Task CheckNativeSubFlowsAsync(Action<bool, string> check, string directory)
    {
        var project = FlowBlox.Core.Provider.Project.FlowBloxProjectManager.Instance.ActiveProject;
        project.ProjectDescription = "Synthetic root description";
        var child = new FlowBlox.Core.Models.FlowBlocks.ExecuteProjectFlowBlock
        {
            Name = "MissingChild",
            ProjectFile = Path.Combine(directory, "missing-child.fbprj")
        };
        project.FlowBloxRegistry.PostProcessFlowBlockCreated(child);
        project.FlowBloxRegistry.Register(child);
        var panel = _window.Panels().OfType<SubFlowsPanel>().Single();
        var view = (FlowBlox.UICore.Avalonia.Views.SubFlowView)panel.Content;
        view.SetProject(project);
        await ActivateNativePanelAsync<FlowBlox.UICore.Avalonia.Views.SubFlowView>(panel);
        await view.EnsureLoadedAsync();
        await view.ViewModel.LoadAsync(true);
        await Task.Delay(150);
        _window.UpdateLayout();
        var model = view.ViewModel;
        File.WriteAllText(Path.Combine(directory, "native-subflow-state.txt"),
            $"Nodes={model.Nodes.Count}, Edges={model.Graph?.Edges.Count}, Loading={model.IsLoading}, Status={model.Status}\n" +
            string.Join("\n", model.Nodes.Select(node => $"{node.Name}: Read={node.CanRead}, Children={node.Node.Project.Children.Count}")));
        check(model.Nodes.Count == 2 && model.Graph.Edges.Count == 1 && model.Nodes.Any(node => !node.CanRead),
            "Native subflow graph loads local dependencies and retains an unavailable project as a disabled card");
        var canvas = view.FindControl<Canvas>("DiagramCanvas");
        check(canvas.Children.OfType<Border>().Count() == 2 &&
              canvas.Children.OfType<global::Avalonia.Controls.Shapes.Path>().Count() == 2,
            "Subflow rendering places both cards with the existing curved edge and arrow geometry");
        SaveNativeControlImage(view, Path.Combine(directory, "native-subflows.png"));
        var firstGraph = model.Graph;
        await model.LoadAsync(true);
        check(!ReferenceEquals(firstGraph, model.Graph) && model.ReloadCommand.CanExecute(null) && !model.IsLoading,
            "Subflow Reload replaces its cached snapshot and restores command availability");
        var standalone = new FlowBlox.Core.Models.Project.FlowBloxProject { ProjectName = "New target" };
        model.SetProject(standalone);
        await model.LoadAsync();
        check(model.Nodes.Count == 1 && model.Nodes[0].Name == "New target" && model.Graph.Edges.Count == 0,
            "Changing the subflow target removes the old dependency graph");
        view.SetProject(project);
    }

    private async Task CheckNativeRuntimeAsync(Action<bool, string> check, string directory)
    {
        var panel = _window.Panels().OfType<RuntimeView>().Single();
        var view = await ActivateNativePanelAsync<FlowBlox.UICore.Avalonia.Views.RuntimeViewControl>(panel);
        var model = view.ViewModel;
        var output = view.FindControl<SelectableTextBlock>("LogOutput");
        var clear = view.FindControl<Button>("ClearOutputButton");
        clear.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        await Task.Run(() =>
        {
            panel.Append("Synthetic warning", FlowBlox.Core.Enums.FlowBloxLogLevel.Warning);
            panel.Append("Synthetic failure", FlowBlox.Core.Enums.FlowBloxLogLevel.Error);
        });
        await Task.Delay(175);
        var runs = output.Inlines.OfType<global::Avalonia.Controls.Documents.Run>().ToArray();
        check(runs.Length == 2 && runs[0].Text.Contains("Synthetic warning") &&
              ReferenceEquals(runs[0].Foreground, global::Avalonia.Media.Brushes.Yellow) &&
              ReferenceEquals(runs[1].Foreground, global::Avalonia.Media.Brushes.LightCoral),
            "Native runtime batches background log entries and preserves warning/error colors");
        output.SelectAll();
        check(output.SelectedText.Contains("Synthetic warning") && output.SelectedText.Contains("Synthetic failure"),
            "Native runtime log text remains selectable across colored runs");
        output.SelectionStart = 0;
        output.SelectionEnd = 0;
        SaveNativeControlImage(view, Path.Combine(directory, "native-runtime.png"));
        panel.Append(new string('x', 31000), FlowBlox.Core.Enums.FlowBloxLogLevel.Warning);
        await Task.Delay(175);
        check(output.Inlines.OfType<global::Avalonia.Controls.Documents.Run>().Sum(run => run.Text.Length) == 30000,
            "Native runtime output retains the original bounded 30000-character tail");
        panel.Append("Pending entry", FlowBlox.Core.Enums.FlowBloxLogLevel.Error);
        clear.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(150);
        check(output.Inlines.Count == 0, "Clear output removes both rendered and pending runtime entries");

        var project = FlowBlox.Core.Provider.Project.FlowBloxProjectManager.Instance.ActiveProject;
        var state = FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<FlowBlox.UICore.Interfaces.IRuntimeStateService>();
        var runtime = new FlowBloxRuntime(project) { Running = true };
        try
        {
            state.AttachRuntime(runtime);
            await Task.Delay(50);
            var pause = view.FindControl<Button>("PauseButton");
            var resume = view.FindControl<Button>("ContinueButton");
            var stop = view.FindControl<Button>("StopButton");
            check(pause.IsEffectivelyEnabled && !resume.IsEffectivelyEnabled && stop.IsEffectivelyEnabled,
                "Runtime state enables native Pause/Stop while Continue is disabled");
            pause.Command.Execute(null);
            await Task.Delay(50);
            check(runtime.Pause && resume.IsEffectivelyEnabled && !pause.IsEffectivelyEnabled,
                "Native Pause changes the real runtime and updates command availability");
            resume.Command.Execute(null);
            await Task.Delay(50);
            check(!runtime.Pause && pause.IsEffectivelyEnabled && !resume.IsEffectivelyEnabled,
                "Native Continue resumes the same runtime");
            var originalStepwise = model.StepwiseExecution;
            var stepwise = view.FindControl<CheckBox>("StepwiseToggle");
            stepwise.IsChecked = !originalStepwise;
            check(runtime.StepwiseExecution == !originalStepwise,
                "Native debugging toggle applies through the shared option/runtime logic");
            stepwise.IsChecked = originalStepwise;
            stop.Command.Execute(null);
            await Task.Delay(50);
            check(runtime.Aborted && !stop.IsEffectivelyEnabled,
                "Native Stop aborts the same runtime and disables repeated stopping");
        }
        finally
        {
            state.ClearRuntime(runtime);
        }
    }

    private async Task CheckNativeLibraryAsync(Action<bool, string> check, string directory)
    {
        var panel = _window.Panels().OfType<ComponentLibraryView>().Single();
        var view = await ActivateNativePanelAsync<FlowBlox.UICore.Avalonia.Views.ComponentLibraryViewControl>(panel);
        File.WriteAllText(Path.Combine(directory, "native-library-layout.txt"),
            $"Panel={panel.Bounds}, View={view.Bounds}, Visible={panel.IsVisible}/{panel.IsEffectivelyVisible}\n" +
            string.Join("\n", panel.GetVisualAncestors().Select(ancestor => $"{ancestor.GetType().Name}: {ancestor.Bounds}, Visible={ancestor.IsVisible}")));
        var model = view.ViewModel;
        var filter = view.FindControl<TextBox>("FilterTextBox");
        filter.Text = "formatflowblock";
        var nodes = FlattenLibraryNodes(model.Nodes).ToArray();
        var match = nodes.Single(node => node.FlowBlock is FlowBlox.Core.Models.FlowBlocks.TextOperations.FormatFlowBlock);
        check(nodes.Any(node => node.IsCategory) && match.IsFlowBlock &&
              nodes.Where(node => node.IsFlowBlock).All(node => node.FlowBlock.GetType().Name.Contains("format", StringComparison.OrdinalIgnoreCase)),
            "Native component filtering preserves category hierarchy and resolves the original FlowBlock type");
        await Task.Delay(75);
        _window.UpdateLayout();
        check(view.GetVisualDescendants().OfType<TreeViewItem>().Any(item => ReferenceEquals(item.DataContext, match)),
            "The filtered native component tree realizes the matching FlowBlock row");
        SaveNativeControlImage(view, Path.Combine(directory, "native-component-library.png"));
        var state = FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<FlowBlox.UICore.Interfaces.IRuntimeStateService>();
        state.SetExternalProjectEditActive(true);
        await Task.Delay(50);
        check(!view.FindControl<TreeView>("LibraryTreeView").IsEffectivelyEnabled,
            "External project editing disables the native component tree");
        state.SetExternalProjectEditActive(false);
        await Task.Delay(50);
        check(view.FindControl<TreeView>("LibraryTreeView").IsEffectivelyEnabled,
            "Leaving the external edit restores the native component tree");

        using var nativeData = FlowBlox.UICore.Avalonia.Utilities.FlowBlockDragData.Create(match.FlowBlock.GetType());
        check(global::Avalonia.Input.DataTransferExtensions.TryGetValue(nativeData,
                FlowBlox.UICore.Avalonia.Utilities.FlowBlockDragData.Format) == match.FlowBlock.GetType().FullName,
            "Native drag data preserves the selected concrete FlowBlock type");
        var graph = ProjectPanelView.GraphControl;
        var type = FlowBlox.UICore.Avalonia.Views.ProjectPanelControl.ResolveDraggedType(nativeData);
        check(graph.ViewModel.CanCreateFlowBlock(type),
            "The native graph accepts the component library's concrete FlowBlock transfer");
        using var invalidData = new global::Avalonia.Input.DataTransfer();
        invalidData.Add(global::Avalonia.Input.DataTransferItem.Create(
            FlowBlox.UICore.Avalonia.Utilities.FlowBlockDragData.Format, typeof(string).FullName));
        check(FlowBlox.UICore.Avalonia.Views.ProjectPanelControl.ResolveDraggedType(invalidData) == null,
            "The native graph rejects a transferred type outside the FlowBlock hierarchy");
    }

    private async Task CheckNativeLibraryTransferAsync(Action<bool, string> check, string directory)
    {
        var type = typeof(FlowBlox.Core.Models.FlowBlocks.TextOperations.FormatFlowBlock);
        var previous = await ReadNativeClipboardTextAsync();
        try
        {
            using var data = FlowBlox.UICore.Avalonia.Utilities.FlowBlockDragData.Create(type);
            await _window.Clipboard.SetDataAsync(data);
            var nativeValue = await _window.Clipboard.TryGetValueAsync(FlowBlox.UICore.Avalonia.Utilities.FlowBlockDragData.Format);
            check(nativeValue == type.FullName,
                "Native FlowBlock transfer preserves the exact concrete type name");
            check(ProjectPanelView.GraphControl.ViewModel.CanCreateFlowBlock(type),
                "The native graph accepts the concrete type retrieved from the platform transfer");
        }
        finally
        {
            if (previous != null)
                await _window.Clipboard.SetTextAsync(previous);
            else
                await _window.Clipboard.ClearAsync();
        }
    }

    private static System.Collections.Generic.IEnumerable<FlowBlox.UICore.ViewModels.ComponentLibrary.ComponentLibraryNodeViewModel> FlattenLibraryNodes(
        System.Collections.Generic.IEnumerable<FlowBlox.UICore.ViewModels.ComponentLibrary.ComponentLibraryNodeViewModel> roots)
    {
        var pending = new System.Collections.Generic.Stack<FlowBlox.UICore.ViewModels.ComponentLibrary.ComponentLibraryNodeViewModel>(roots);
        while (pending.TryPop(out var node))
        {
            yield return node;
            foreach (var child in node.Children)
                pending.Push(child);
        }
    }

    private async Task<string> ReadNativeClipboardTextAsync()
    {
        for (var attempt = 0; attempt < 8; attempt++)
        {
            try
            {
                return await _window.Clipboard.TryGetTextAsync();
            }
            catch (System.Runtime.InteropServices.COMException exception)
                when (exception.HResult == unchecked((int)0x800401D0) && attempt < 7)
            {
                await Task.Delay(25);
            }
        }
        return null;
    }

    private async Task CheckNativeManagedObjectsAsync(Action<bool, string> check, string directory)
    {
        var project = FlowBlox.Core.Provider.Project.FlowBloxProjectManager.Instance.ActiveProject;
        var target = new FlowBlox.Core.Models.Components.IO.FileObject { Name = "SyntheticFile" };
        project.FlowBloxRegistry.PostProcessManagedObjectCreated(target);
        project.FlowBloxRegistry.RegisterManagedObject(target);
        var panel = _window.Panels().OfType<ManagedObjectsView>().Single();
        var view = await ActivateNativePanelAsync<FlowBlox.UICore.Avalonia.Views.ManagedObjectsViewControl>(panel);
        await Task.Delay(100);
        var model = view.ViewModel;
        var row = model.ManagedObjects.Single(entry => ReferenceEquals(entry.ManagedObject, target));
        view.FindControl<DataGrid>("ManagedObjectsListView").SelectedItem = row;
        check(model.HasManagedObjects && ReferenceEquals(model.SelectedEntry.ManagedObject, target) && model.EditCommand.CanExecute(null),
            "Native managed-object selection keeps registry identity and enables editing");
        var invoked = false;
        row.Actions.Clear();
        row.Actions.Add(new FlowBlox.UICore.Shared.Models.WorkspaceAction
        {
            DisplayName = "Synthetic action",
            IsEnabled = true,
            Command = new FlowBlox.UICore.Shared.Commands.RelayCommand(() => invoked = true),
            Icon = target.Icon16
        });
        model.SelectedEntry = null;
        model.SelectedEntry = row;
        var actions = view.FindControl<Button>("ActionsDropDownButton");
        check(actions.IsEffectivelyEnabled, "Selecting managed-object actions enables the native dropdown");
        var actionsFlyout = (MenuFlyout)actions.Flyout;
        actionsFlyout.ShowAt(actions);
        await Task.Delay(75);
        var actionsPresenter = (MenuFlyoutPresenter)actionsFlyout.Popup.Child;
        var actionItem = actionsPresenter.ContainerFromIndex(0) as MenuItem;
        check(actionItem != null && actionItem.Command != null && actionItem.Icon is Control,
            "Native managed-object action items bind their commands and render a separate icon control");
        actionItem.Command.Execute(null);
        check(invoked, "The native managed-object dropdown invokes its selected action");
        SaveNativeControlImage(actionsPresenter, Path.Combine(directory, "native-managed-actions.png"));
        actionsFlyout.Hide();
        SaveNativeControlImage(view, Path.Combine(directory, "native-managed-objects.png"));

        var state = FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<FlowBlox.UICore.Interfaces.IRuntimeStateService>();
        state.SetExternalProjectEditActive(true);
        await Task.Delay(50);
        check(model.IsReadOnly && !model.DeleteCommand.CanExecute(null) && !model.AddCommand.CanExecute(null) && model.EditCommand.CanExecute(null),
            "Runtime read-only mode blocks managed-object mutation while retaining inspection");
        state.SetExternalProjectEditActive(false);
        await Task.Delay(50);
        model.SelectedEntry = model.ManagedObjects.Single(entry => ReferenceEquals(entry.ManagedObject, target));
        model.DeleteCommand.Execute(null);
        await Task.Delay(75);
        check(!project.FlowBloxRegistry.GetManagedObjects().Contains(target),
            "Native managed-object deletion uses the existing registry action");
        var provider = FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<FlowBlox.UICore.Interfaces.IFlowBloxProjectComponentProvider>();
        provider.GetCurrentChangelist().Undo();
        await Task.Delay(75);
        check(project.FlowBloxRegistry.GetManagedObjects().Contains(target),
            "Undo restores the native managed-object deletion through the existing changelist");
    }

    private async Task CheckNativeTestsAsync(Action<bool, string> check, string directory)
    {
        var project = FlowBlox.Core.Provider.Project.FlowBloxProjectManager.Instance.ActiveProject;
        var registry = project.FlowBloxRegistry;
        var format = new FlowBlox.Core.Models.FlowBlocks.TextOperations.FormatFlowBlock
        {
            Name = "SyntheticFormat",
            FormatExpression = "Synthetic result"
        };
        format.ReferencedFlowBlocks.Add(registry.GetStartFlowBlock());
        registry.PostProcessFlowBlockCreated(format);
        registry.Register(format);
        var passing = CreateNativeTestDefinition(registry, format, "Passing", "Synthetic result");
        var failing = CreateNativeTestDefinition(registry, format, "Failing", "Mismatch");
        var panel = _window.Panels().OfType<TestView>().Single();
        panel.AfterProjectFullyInitialized();
        var view = await ActivateNativePanelAsync<FlowBlox.UICore.Avalonia.Views.TestViewControl>(panel);
        var model = view.ViewModel;
        var grid = view.FindControl<DataGrid>("TestCasesListView");
        check(model.TestCases.Count == 2 && model.RunCommand.CanExecute(null),
            "Native test workspace lists registry definitions and offers running all with no selection");
        model.RunCommand.Execute(null);
        check(!model.RunCommand.CanExecute(null), "A running native test batch prevents concurrent reentry");
        for (var attempt = 0; attempt < 200 && !model.RunCommand.CanExecute(null); attempt++)
            await Task.Delay(25);

        var passed = model.TestCases.Single(row => ReferenceEquals(row.TestDefinition, passing));
        var failed = model.TestCases.Single(row => ReferenceEquals(row.TestDefinition, failing));
        check(passed.Status == FlowBlox.UICore.ViewModels.TestView.TestCaseStatus.Succeeded &&
              failed.Status == FlowBlox.UICore.ViewModels.TestView.TestCaseStatus.Failed,
            "The native test workspace runs the existing Core executor and displays real pass/fail results");
        grid.SelectedItem = failed;
        check(model.OpenProtocolCommand.CanExecute(null) && File.Exists(failed.ProtocolPath),
            "Selecting the failed native test enables its generated execution protocol");
        await Task.Delay(75);
        _window.UpdateLayout();
        SaveNativeControlImage(view, Path.Combine(directory, "native-tests.png"));
        var protocol = failed.ProtocolPath;
        model.ResetStatusCommand.Execute(null);
        check(failed.Status == FlowBlox.UICore.ViewModels.TestView.TestCaseStatus.None &&
              passed.Status == FlowBlox.UICore.ViewModels.TestView.TestCaseStatus.Succeeded && !File.Exists(protocol),
            "Native Reset clears only the selected test status and removes its protocol");
        grid.SelectAll();
        check(grid.SelectedItems.Count == 2 && !model.EditCommand.CanExecute(null),
            "Native test multi-selection disables single-definition editing");
        var state = FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<FlowBlox.UICore.Interfaces.IRuntimeStateService>();
        state.SetExternalProjectEditActive(true);
        await Task.Delay(50);
        check(!model.RunCommand.CanExecute(null) && !model.CreateCommand.CanExecute(null) && !model.DeleteCommand.CanExecute(null),
            "External project editing blocks native test execution and mutations");
        state.SetExternalProjectEditActive(false);
        grid.SelectedItems.Clear();
        model.ResetStatusCommand.Execute(null);
    }

    private static FlowBlox.Core.Models.Testing.FlowBloxTestDefinition CreateNativeTestDefinition(
        FlowBlox.Core.Provider.Registry.FlowBloxRegistry registry,
        FlowBlox.Core.Models.FlowBlocks.TextOperations.FormatFlowBlock format,
        string name,
        string expected)
    {
        var definition = new FlowBlox.Core.Models.Testing.FlowBloxTestDefinition { Name = name };
        registry.PostProcessManagedObjectCreated(definition);
        var dataset = new FlowBlox.Core.Models.Testing.FlowBlockTestDataset { FlowBlock = format, Execute = true };
        dataset.FlowBloxTestConfigurations.Add(new FlowBlox.Core.Models.Testing.FlowBloxFieldTestConfiguration
        {
            FieldElement = format.ResultField,
            SelectionMode = FlowBlox.Core.Enums.FlowBloxTestConfigurationSelectionMode.UserInput_ExpectedValue,
            UserInput = expected
        });
        definition.Entries.Add(dataset);
        registry.RegisterManagedObject(definition);
        return definition;
    }
}
