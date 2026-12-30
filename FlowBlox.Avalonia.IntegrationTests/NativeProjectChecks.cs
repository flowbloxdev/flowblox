using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using FlowBlox.AvaloniaDesktop.Services;
using FlowBlox.AvaloniaDesktop.Providers;
using FlowBlox.UICore.Services;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.FlowBlocks.TextOperations;
using FlowBlox.Core.Provider.Project;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.Avalonia.Views;
using FlowBlox.UICore.Shared.Models;
using FlowBlox.UICore.Utilities;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeProjectAsync(Action<bool, string> check, string directory)
    {
        var project = FlowBloxProjectManager.Instance.ActiveProject;
        var registry = project.FlowBloxRegistry;
        var block = registry.CreateFlowBlockUnregistered<FormatFlowBlock>();
        block.Name = "NativeTarget";
        block.FormatExpression = "Synthetic result";
        block.Location = new System.Drawing.Point(420, 220);
        registry.PostProcessFlowBlockCreated(block);
        registry.Register(block);
        _window.ActivatePanel(ProjectPanelView);
        _window.UpdateUI();
        var view = ProjectPanelView.GraphControl;
        for (var attempt = 0; attempt < 30 && view.Bounds.Width <= 0; attempt++)
        {
            await Task.Delay(50);
            _window.UpdateLayout();
        }
        var model = view.ViewModel;
        var canvas = view.FindControl<ProjectGraphCanvas>("GraphCanvas");
        var target = model.Nodes.Single(node => ReferenceEquals(node.InternalFlowBlock, block));
        var start = model.Nodes.Single(node => node.InternalFlowBlock is StartFlowBlock);
        start.X = 40;
        start.Y = 40;
        var changelist = FlowBloxServiceLocator.Instance.GetService<FlowBloxProjectComponentProvider>().GetCurrentChangelist();
        check(canvas.Cards.Count == model.Nodes.Count && target.Rows.Any(row => row.Value == "Synthetic result"),
            "Native ProjectPanel renders the live registry and existing card property rows");

        var original = new GraphPoint(target.X, target.Y);
        var press = new Point(target.X + 50, target.Y + 12);
        var pointer = PressNativeGraph(canvas.Cards[target], canvas, press);
        check(target.IsSelected && ReferenceEquals(pointer.Captured, canvas),
            "A routed native card press selects its domain block and captures the graph");
        MoveNativeGraph(canvas, pointer, new Point(press.X + 60, press.Y + 40));
        ReleaseNativeGraph(canvas, pointer, new Point(press.X + 60, press.Y + 40));
        check(target.X != original.X && target.Y != original.Y && pointer.Captured == null && changelist.CanUndo,
            "Native card dragging commits a real move action and releases pointer capture");
        var moved = new GraphPoint(target.X, target.Y);
        canvas.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Z, KeyModifiers = KeyModifiers.Control });
        check(target.X == original.X && target.Y == original.Y,
            "Native Ctrl+Z restores the original card position without replacing its domain block");
        canvas.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Y, KeyModifiers = KeyModifiers.Control });
        check(target.X == moved.X && target.Y == moved.Y,
            "Native Ctrl+Y restores the drag destination through the original changelist");

        model.ConnectionModeCommand.Execute(null);
        var from = new Point(start.X + 50, start.Y + 12);
        var to = new Point(target.X + 50, target.Y + 12);
        pointer = PressNativeGraph(canvas.Cards[start], canvas, from);
        var connectionStarted = canvas.PreviewStart != null;
        var targetAllowed = model.CanPreviewConnection(start, target);
        var targetAtRelease = model.GetNodeAt(new GraphPoint(to.X, to.Y));
        MoveNativeGraph(canvas, pointer, to);
        ReleaseNativeGraph(canvas, pointer, to);
        await Task.Delay(25);
        File.WriteAllText(Path.Combine(directory, "native-project-connection.txt"),
            $"Started={connectionStarted}; Allowed={targetAllowed}; Target={targetAtRelease?.Name}; Expected={target.Name}; Mode={model.IsConnectionMode}; " +
            string.Join("; ", model.Arrows.Select(arrow => $"{arrow.From.Name}->{arrow.To.Name}:{arrow.Kind}")));
        check(model.Arrows.Any(arrow => ReferenceEquals(arrow.From, start) && ReferenceEquals(arrow.To, target) && arrow.Kind == "invoke"),
            "A routed native connection gesture updates the original flow and renders its invocation arrow");
        changelist.Undo();
        check(!model.Arrows.Any(arrow => ReferenceEquals(arrow.From, start) && ReferenceEquals(arrow.To, target)),
            "Undo removes the native connection through the existing graph action");
        changelist.Redo();
        model.SelectModeCommand.Execute(null);
        var scroll = view.FindControl<ScrollViewer>("CanvasScrollViewer");
        scroll.Offset = new Vector(150, 100);
        var panOffset = scroll.Offset;
        var panPoint = new Point(panOffset.X + 100, panOffset.Y + 100);
        pointer = PressNativeGraph(canvas, canvas, panPoint, button: MouseButton.Middle);
        MoveNativeGraph(canvas, pointer, new Point(panPoint.X + 40, panPoint.Y + 20));
        ReleaseNativeGraph(canvas, pointer, panPoint);
        check(scroll.Offset.X < panOffset.X && scroll.Offset.Y < panOffset.Y && pointer.Captured == null,
            "Native middle-button panning moves the viewport and releases capture");
        scroll.Offset = default;
        model.SelectNode(target, false, false);
        var beforePaste = model.Nodes.Count;
        view.CopySelection();
        view.PasteSelection();
        check(model.Nodes.Count == beforePaste + 1 && model.SelectedNode != target,
            "Native copy and paste create a distinct floating block through the existing deep-copy logic");
        check(view.ExecuteEscapeShortcut() && model.Nodes.Count == beforePaste,
            "Escape cancels the floating insertion and removes its pending create action");

        var state = RuntimeStateService.Shared;
        state.SetExternalProjectEditActive(true);
        var positionBeforeReadOnlyDrag = new GraphPoint(target.X, target.Y);
        pointer = PressNativeGraph(canvas.Cards[target], canvas, to);
        MoveNativeGraph(canvas, pointer, new Point(to.X + 50, to.Y + 50));
        ReleaseNativeGraph(canvas, pointer, to);
        check(target.X == positionBeforeReadOnlyDrag.X && target.Y == positionBeforeReadOnlyDrag.Y && !model.CanCreateFlowBlock(typeof(FormatFlowBlock)),
            "External project editing prevents native dragging and new FlowBlock creation");
        state.SetExternalProjectEditActive(false);

        using var data = FlowBlockDragData.Create(typeof(FormatFlowBlock));
        var transferredType = ProjectPanelControl.ResolveDraggedType(data);
        var creation = model.CreateFlowBlockAsync(transferredType, new GraphPoint(60, 440), 300, 200);
        var nameDialog = await WaitNativeOwnedAsync<EditValueWindow>(_window);
        try
        {
            nameDialog.FindControl<TextBox>("ValueTextBox").Text = "NativeDropped";
            InvokeOptionsButton(nameDialog.FindControl<Button>("SaveButton"));
            var inserted = await creation;
            check(inserted?.InternalFlowBlock.Name == "NativeDropped" && canvas.Cards.ContainsKey(inserted),
                "A native library transfer creates the requested FlowBlock after its native name dialog accepts it");
            changelist.Undo();
            check(!model.Nodes.Any(node => node.Name == "NativeDropped"),
                "Undo removes the block created from the native component transfer");
            changelist.Redo();
            check(model.Nodes.Any(node => node.Name == "NativeDropped"),
                "Redo restores the transferred block and its native card");
        }
        finally
        {
            if (nameDialog.IsVisible)
                nameDialog.Close(false);
        }
        await CheckNativeGraphSelectionAndIndexAsync(view, start, target, check, directory);
        view.UpdateLayout();
        SaveNativeControlImage(view, Path.Combine(directory, "native-project-workflows.png"));
        await CheckNativeConnectionCancellationAsync(check);
        await CheckContextMenusAsync(directory, check);
        await CheckHostedFocusAsync(check);
    }
}
