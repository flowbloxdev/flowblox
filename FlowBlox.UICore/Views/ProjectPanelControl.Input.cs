using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.Shared.Models;
using FlowBlox.UICore.Shared.Utilities;
using FlowBlox.UICore.ViewModels.ProjectPanel;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class ProjectPanelControl
{
    private FlowBlockNodeViewModel? _draggedNode;
    private FlowBlockNodeViewModel? _connectionStart;
    private readonly Dictionary<FlowBlockNodeViewModel, GraphPoint> _dragOrigins = new();
    private Point _pressPosition;
    private Point _lastViewportPosition;
    private Vector _panOffset;
    private bool _panning;
    private bool _marquee;
    private IPointer? _capturedPointer;

    private void Graph_Pressed(object? sender, PointerPressedEventArgs e)
    {
        var ancestors = (e.Source as Visual)?.GetSelfAndVisualAncestors().ToArray() ?? Array.Empty<Visual>();
        var position = e.GetPosition(GraphCanvas);
        var properties = e.GetCurrentPoint(GraphCanvas).Properties;
        if (ancestors.OfType<ScrollBar>().Any() || ancestors.OfType<Thumb>().Any() ||
            (ancestors.OfType<TextBox>().Any() && !properties.IsMiddleButtonPressed))
            return;
        _lastViewportPosition = e.GetPosition(CanvasScrollViewer);
        GraphCanvas.Focus();
        if (properties.IsMiddleButtonPressed)
        {
            _panning = true;
            _pressPosition = e.GetPosition(CanvasScrollViewer);
            _panOffset = CanvasScrollViewer.Offset;
            Capture(e.Pointer);
            e.Handled = true;
            return;
        }
        if (_floatingNode != null && properties.IsLeftButtonPressed)
        {
            ViewModel.CommitNodeMove(_floatingNode, ToModel(_floatingOrigin!), ToModel(new GraphPoint(_floatingNode.X, _floatingNode.Y)));
            _floatingNode = null;
            EndInteraction();
            e.Handled = true;
            return;
        }
        var card = ancestors.OfType<FlowBlockCard>().FirstOrDefault();
        if (card != null)
        {
            var node = card.Node;
            if (properties.IsRightButtonPressed)
            {
                if (!node.IsSelected)
                    ViewModel.SelectNode(node, false, false);
                return;
            }
            if (!properties.IsLeftButtonPressed)
                return;
            if (ViewModel.IsConnectionMode)
            {
                if (!ViewModel.CanStartConnectionFrom(node))
                    return;
                _connectionStart = node;
                ViewModel.BeginConnectionPreview(node);
                GraphCanvas.PreviewStart = new Point(node.X + node.Width / 2, node.Y + node.Height / 2);
                GraphCanvas.PreviewEnd = position;
                Capture(e.Pointer);
                _edgeScrollTimer.Start();
                e.Handled = true;
                return;
            }
            var toggle = e.KeyModifiers.HasFlag(KeyModifiers.Control);
            var extend = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            if (!node.IsSelected || toggle || extend)
                ViewModel.SelectNode(node, toggle, extend);
            var row = ancestors.OfType<FlowBlockCardRow>().FirstOrDefault();
            if (row != null)
            {
                ViewModel.SelectRow(row.Row);
                if (e.ClickCount == 2)
                    ViewModel.OpenRowTarget(row.Row);
                e.Handled = true;
                return;
            }
            if (e.ClickCount == 2)
            {
                if (ViewModel.EditSelectionCommand.CanExecute(null))
                    ViewModel.EditSelectionCommand.Execute(null);
                e.Handled = true;
                return;
            }
            if (ViewModel.IsProjectEditingReadOnly || !node.IsSelected)
                return;
            _draggedNode = node;
            _pressPosition = position;
            _dragOrigins.Clear();
            foreach (var selected in ViewModel.SelectedNodes)
                _dragOrigins[selected] = new GraphPoint(selected.X, selected.Y);
            Capture(e.Pointer);
            _edgeScrollTimer.Start();
            e.Handled = true;
            return;
        }
        var arrow = GraphCanvas.HitArrow(position);
        if (arrow != null && (properties.IsLeftButtonPressed || properties.IsRightButtonPressed))
        {
            ViewModel.SelectArrow(arrow);
            GraphCanvas.ContextMenu = new ContextMenu
            {
                ItemsSource = new[]
                {
                    new MenuItem
                    {
                        Header = Shared.Resources.ProjectPanelTexts.Get("ContextMenu_RemoveConnection"),
                        Command = ViewModel.RemoveConnectionCommand,
                        CommandParameter = arrow
                    }
                }
            };
            e.Handled = properties.IsLeftButtonPressed;
            return;
        }
        GraphCanvas.ContextMenu = null;
        if (properties.IsLeftButtonPressed && ViewModel.CanStartMarqueeSelection)
        {
            _pressPosition = position;
            _marquee = true;
            ViewModel.SelectNodesInRectangle(new GraphRect(position.X, position.Y, 0, 0));
            Capture(e.Pointer);
            _edgeScrollTimer.Start();
            e.Handled = true;
        }
    }

    private void Capture(IPointer pointer)
    {
        _capturedPointer = pointer;
        pointer.Capture(GraphCanvas);
    }

    private void Graph_Moved(object? sender, PointerEventArgs e)
    {
        _lastViewportPosition = e.GetPosition(CanvasScrollViewer);
        if (_panning)
        {
            var delta = _lastViewportPosition - _pressPosition;
            CanvasScrollViewer.Offset = new Vector(Math.Max(0, _panOffset.X - delta.X), Math.Max(0, _panOffset.Y - delta.Y));
            e.Handled = true;
            return;
        }
        MoveInteraction(e.GetPosition(GraphCanvas));
    }

    private void MoveInteraction(Point position)
    {
        if (_floatingNode != null)
            ViewModel.MoveNodeToCanvasPosition(_floatingNode, new GraphPoint(position.X, position.Y), CanvasScrollViewer.Viewport.Width / 2, CanvasScrollViewer.Viewport.Height / 2);
        if (_draggedNode != null)
        {
            var original = _dragOrigins[_draggedNode];
            var snapped = ViewModel.GetSnappedNodePosition(_draggedNode, original.X + position.X - _pressPosition.X, original.Y + position.Y - _pressPosition.Y);
            var dx = snapped.X - original.X;
            var dy = snapped.Y - original.Y;
            foreach (var pair in _dragOrigins)
            {
                pair.Key.X = Math.Max(0, pair.Value.X + dx);
                pair.Key.Y = Math.Max(0, pair.Value.Y + dy);
                ViewModel.EnsureCanvasContainsNode(pair.Key, CanvasScrollViewer.Viewport.Width / 2, CanvasScrollViewer.Viewport.Height / 2);
            }
            ViewModel.NotifyNodeMoved();
        }
        if (_connectionStart != null)
        {
            var target = ViewModel.GetNodeAt(new GraphPoint(position.X, position.Y));
            var validTarget = target != null && ViewModel.CanPreviewConnection(_connectionStart, target);
            GraphCanvas.PreviewIsBlocked = target != null && !validTarget;
            GraphCanvas.PreviewIsIteration = ViewModel.IsIterationContextConnectionMode;
            GraphCanvas.Cursor = new Cursor(GraphCanvas.PreviewIsBlocked ? StandardCursorType.No : StandardCursorType.Cross);
            var sourceBounds = new GraphRect(_connectionStart.X, _connectionStart.Y, _connectionStart.Width, _connectionStart.Height);
            var sourceCenter = new GraphPoint(_connectionStart.X + _connectionStart.Width / 2, _connectionStart.Y + _connectionStart.Height / 2);
            var start = GraphGeometry.GetEdgePoint(sourceBounds, sourceCenter, new GraphPoint(position.X, position.Y));
            var end = new GraphPoint(position.X, position.Y);
            if (validTarget)
            {
                var targetBounds = new GraphRect(target!.X, target.Y, target.Width, target.Height);
                (start, end) = GraphGeometry.GetConnectionEndpoints(sourceBounds, targetBounds, 0);
            }
            GraphCanvas.PreviewStart = new Point(start.X, start.Y);
            GraphCanvas.PreviewEnd = new Point(end.X, end.Y);
        }
        if (_marquee)
        {
            GraphCanvas.SelectionRectangle = new GraphRect(Math.Min(position.X, _pressPosition.X), Math.Min(position.Y, _pressPosition.Y),
                Math.Abs(position.X - _pressPosition.X), Math.Abs(position.Y - _pressPosition.Y));
            ViewModel.SelectNodesInRectangle(GraphCanvas.SelectionRectangle);
        }
        GraphCanvas.InvalidateGraph();
    }

    private void Graph_Released(object? sender, PointerReleasedEventArgs e)
    {
        if (_draggedNode != null)
        {
            var from = _dragOrigins[_draggedNode];
            ViewModel.CommitNodeMove(_draggedNode, ToModel(from), ToModel(new GraphPoint(_draggedNode.X, _draggedNode.Y)), _dragOrigins);
        }
        var source = _connectionStart;
        var position = e.GetPosition(GraphCanvas);
        var target = source == null ? null : ViewModel.GetNodeAt(new GraphPoint(position.X, position.Y));
        EndInteraction();
        if (source != null && target != null)
        {
            ViewModel.ConnectNodes(source, target);
        }
    }

    private void Graph_CaptureLost(object? sender, PointerCaptureLostEventArgs e) => CancelPointerInteraction();

    private void CancelPointerInteraction()
    {
        foreach (var original in _dragOrigins)
        {
            original.Key.X = original.Value.X;
            original.Key.Y = original.Value.Y;
        }
        if (_dragOrigins.Count > 0)
            ViewModel.NotifyNodeMoved();
        EndInteraction();
    }

    private void EndInteraction()
    {
        _draggedNode = null;
        _connectionStart = null;
        _dragOrigins.Clear();
        _marquee = false;
        _panning = false;
        GraphCanvas.SelectionRectangle = null;
        GraphCanvas.PreviewStart = null;
        GraphCanvas.PreviewEnd = null;
        GraphCanvas.Cursor = Cursor.Default;
        ViewModel.EndConnectionPreview();
        _edgeScrollTimer?.Stop();
        var pointer = _capturedPointer;
        _capturedPointer = null;
        pointer?.Capture(null);
        GraphCanvas.InvalidateGraph();
    }

    private void EdgeScroll_Tick(object? sender, EventArgs e)
    {
        var viewport = CanvasScrollViewer.Viewport;
        var offset = CanvasScrollViewer.Offset;
        var dx = EdgeSpeed(_lastViewportPosition.X, viewport.Width);
        var dy = EdgeSpeed(_lastViewportPosition.Y, viewport.Height);
        CanvasScrollViewer.Offset = new Vector(
            Math.Clamp(offset.X + dx, 0, Math.Max(0, CanvasScrollViewer.Extent.Width - viewport.Width)),
            Math.Clamp(offset.Y + dy, 0, Math.Max(0, CanvasScrollViewer.Extent.Height - viewport.Height)));
        if (offset != CanvasScrollViewer.Offset)
            MoveInteraction(new Point(_lastViewportPosition.X + CanvasScrollViewer.Offset.X, _lastViewportPosition.Y + CanvasScrollViewer.Offset.Y));
    }

    private static double EdgeSpeed(double position, double extent) => position < 24 ? -12 : position > extent - 24 ? 12 : 0;

    private static System.Drawing.Point ToModel(GraphPoint point) => new((int)Math.Round(point.X), (int)Math.Round(point.Y));

    private void Graph_DragOver(object? sender, DragEventArgs e)
    {
        var type = ResolveDraggedType(e.DataTransfer);
        e.DragEffects = ViewModel.CanCreateFlowBlock(type!) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void Graph_Drop(object? sender, DragEventArgs e)
    {
        var type = ResolveDraggedType(e.DataTransfer);
        if (!ViewModel.CanCreateFlowBlock(type!))
            return;
        var position = e.GetPosition(GraphCanvas);
        await ViewModel.CreateFlowBlockAsync(type!, new GraphPoint(position.X, position.Y),
            CanvasScrollViewer.Viewport.Width / 2, CanvasScrollViewer.Viewport.Height / 2);
        e.Handled = true;
    }

    public static Type? ResolveDraggedType(IDataTransfer data)
    {
        var typeName = data.TryGetValue(FlowBlockDragData.Format);
        if (string.IsNullOrWhiteSpace(typeName))
            return null;
        return AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType(typeName, throwOnError: false))
            .FirstOrDefault(type => type != null && !type.IsAbstract && typeof(BaseFlowBlock).IsAssignableFrom(type));
    }
}
