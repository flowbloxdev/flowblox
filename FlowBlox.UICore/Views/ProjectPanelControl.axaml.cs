using System.ComponentModel;
using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.UICore.Shared.Models;
using FlowBlox.UICore.ViewModels.ProjectPanel;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class ProjectPanelControl : UserControl, IDisposable
{
    private readonly DispatcherTimer _edgeScrollTimer;
    private FlowBlockNodeViewModel? _floatingNode;
    private GraphPoint? _floatingOrigin;
    private bool _disposed;

    public ProjectPanelViewModel ViewModel { get; }
    public event EventHandler? TransactionMonitorRequested;
    public event EventHandler? IterationHelpRequested;
    public event EventHandler? UndoRequested;
    public event EventHandler? RedoRequested;
    public int SelectedNodeCount => ViewModel.SelectedNodes.Count();
    public bool CanCopySelection => ViewModel.CanCopySelection;
    public bool CanPasteSelection => ViewModel.CanPasteSelection;
    public bool CanHandleHostedShortcut => (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Visual)?
        .GetSelfAndVisualAncestors().Contains(this) == true;
    public bool IsTextInputFocusActive => (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Visual)?
        .GetSelfAndVisualAncestors().OfType<TextBox>().Any() == true;

    public ProjectPanelControl(ProjectPanelViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        GraphCanvas.Initialize(viewModel);
        GraphCanvas.AddHandler(PointerPressedEvent, Graph_Pressed, RoutingStrategies.Tunnel);
        GraphCanvas.PointerMoved += Graph_Moved;
        GraphCanvas.PointerReleased += Graph_Released;
        GraphCanvas.PointerCaptureLost += Graph_CaptureLost;
        GraphCanvas.KeyDown += Graph_KeyDown;
        GraphCanvas.KeyUp += Graph_KeyUp;
        AddHandler(DragDrop.DragOverEvent, Graph_DragOver);
        AddHandler(DragDrop.DropEvent, Graph_Drop);
        viewModel.PropertyChanged += Model_InteractionChanged;
        viewModel.Nodes.CollectionChanged += Model_NodesChanged;
        _edgeScrollTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(20), DispatcherPriority.Input, EdgeScroll_Tick);
        _edgeScrollTimer.Stop();
    }

    public void RefreshProject() => ViewModel.Refresh();
    public void SyncNodeSizesToModel() => ViewModel.SyncNodeSizesToModel();
    public void PrepareNodeLocationForStorage() => ViewModel.PrepareNodeLocationForStorage();
    public void RestoreNodeLocationAfterStorage() => ViewModel.RestoreNodeLocationAfterStorage();
    public void ResetNotifications(BaseRuntime? runtime) => ViewModel.ResetNotifications(runtime);
    public void UpdateRuntimeState(bool running, bool paused, bool externalEditing) => ViewModel.UpdateRuntimeState(running, paused, externalEditing);
    public void MarkRuntimeFocus(BaseFlowBlock block) => ViewModel.MarkRuntimeFocus(block);
    public void CopySelection() => ViewModel.CopySelection();

    public void PasteSelection()
    {
        var node = ViewModel.PasteCopiedSelection(CanvasScrollViewer.Viewport.Width / 2, CanvasScrollViewer.Viewport.Height / 2);
        if (node == null)
            return;
        _floatingNode = node;
        _floatingOrigin = new GraphPoint(node.X, node.Y);
        ViewModel.MoveNodeToCanvasPosition(node,
            new GraphPoint(CanvasScrollViewer.Offset.X + 40, CanvasScrollViewer.Offset.Y + 40),
            CanvasScrollViewer.Viewport.Width / 2, CanvasScrollViewer.Viewport.Height / 2);
        GraphCanvas.Focus();
        _edgeScrollTimer.Start();
    }

    public bool ExecuteDeleteShortcut()
    {
        var parameter = ViewModel.SelectedArrow;
        var command = parameter == null ? ViewModel.DeleteSelectionCommand : ViewModel.RemoveConnectionCommand;
        if (!command.CanExecute(parameter))
            return false;
        command.Execute(parameter);
        return true;
    }

    public bool ExecuteEscapeShortcut()
    {
        if (_connectionStart != null)
        {
            EndInteraction();
            return true;
        }
        if (_floatingNode == null)
            return false;
        ViewModel.CancelInsertedNode(_floatingNode);
        _floatingNode = null;
        EndInteraction();
        return true;
    }

    public bool ExecuteSelectionShortcut(Key key)
    {
        var command = key switch
        {
            Key.Left => ViewModel.SelectLeftCommand,
            Key.Right => ViewModel.SelectRightCommand,
            Key.Up => ViewModel.SelectUpCommand,
            Key.Down => ViewModel.SelectDownCommand,
            Key.A => ViewModel.SelectAllCommand,
            _ => null
        };
        if (command?.CanExecute(null) != true)
            return false;
        command.Execute(null);
        return true;
    }

    public void ActivateTemporaryConnectionShortcut() => ViewModel.SetTemporaryConnectionMode(true);

    private void Graph_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled || IsTextInputFocusActive)
            return;
        if (e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift))
            ActivateTemporaryConnectionShortcut();
        else if (e.KeyModifiers == KeyModifiers.None)
        {
            if (e.Key == Key.Escape)
                e.Handled = ExecuteEscapeShortcut();
            if (e.Key == Key.Delete)
                e.Handled = ExecuteDeleteShortcut();
        }
        else if (e.KeyModifiers == KeyModifiers.Control)
        {
            if (e.Key == Key.Z)
            {
                UndoRequested?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.Key == Key.Y)
            {
                RedoRequested?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.Key == Key.C)
            {
                CopySelection();
                e.Handled = true;
            }
            else if (e.Key == Key.V)
            {
                PasteSelection();
                e.Handled = true;
            }
            else
                e.Handled = ExecuteSelectionShortcut(e.Key);
        }
    }

    private void Graph_KeyUp(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != (KeyModifiers.Control | KeyModifiers.Shift))
            ViewModel.SetTemporaryConnectionMode(false);
    }

    private void Model_InteractionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ProjectPanelViewModel.IsProjectEditingReadOnly) && ViewModel.IsProjectEditingReadOnly)
        {
            ExecuteEscapeShortcut();
            EndInteraction();
        }
        if (e.PropertyName == nameof(ProjectPanelViewModel.IsConnectionMode) && !ViewModel.IsConnectionMode && _connectionStart != null)
            EndInteraction();
    }

    private void Model_NodesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if ((_draggedNode != null && !ViewModel.Nodes.Contains(_draggedNode)) ||
            (_connectionStart != null && !ViewModel.Nodes.Contains(_connectionStart)) ||
            (_floatingNode != null && !ViewModel.Nodes.Contains(_floatingNode)))
        {
            _floatingNode = null;
            EndInteraction();
        }
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        if (CanHandleHostedShortcut)
            return;
        ViewModel.SetTemporaryConnectionMode(false);
        CancelPointerInteraction();
        ExecuteEscapeShortcut();
    }

    private void TransactionMonitor_Click(object? sender, RoutedEventArgs e) => TransactionMonitorRequested?.Invoke(this, EventArgs.Empty);
    private void IterationHelp_Click(object? sender, RoutedEventArgs e) => IterationHelpRequested?.Invoke(this, EventArgs.Empty);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _edgeScrollTimer.Stop();
        ViewModel.PropertyChanged -= Model_InteractionChanged;
        ViewModel.Nodes.CollectionChanged -= Model_NodesChanged;
        EndInteraction();
        GraphCanvas.Dispose();
        ViewModel.Dispose();
    }
}
