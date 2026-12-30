using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Project;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.SubFlows;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class SubFlowView : UserControl, IDisposable
{
    private Point _panStart;
    private Vector _panOffset;
    private IPointer? _panPointer;
    private bool _disposed;

    public SubFlowViewModel ViewModel { get; } = new();
    public Func<bool>? CanLoad { get; set; }
    public Func<SubFlowProject, Task>? OpenProject { get; set; }
    public Action<string>? ShowDescription { get; set; }
    public Action<FlowBloxProject>? ShowNotice { get; set; }

    public SubFlowView()
    {
        InitializeComponent();
        DataContext = ViewModel;
        ViewModel.GraphChanged += GraphChanged;
        AttachedToVisualTree += View_Attached;
        DetachedFromVisualTree += View_Detached;
    }

    public void SetProject(FlowBloxProject? project)
    {
        ViewModel.SetProject(project);
        _ = EnsureLoadedAsync();
    }

    public void SetProjectSpace(SubFlowReference? reference)
    {
        ViewModel.SetProjectSpace(reference);
        _ = EnsureLoadedAsync();
    }

    public Task EnsureLoadedAsync() => !_disposed && (CanLoad?.Invoke() ?? IsEffectivelyVisible)
        ? ViewModel.LoadAsync()
        : Task.CompletedTask;

    private async void View_Attached(object? sender, VisualTreeAttachmentEventArgs e) => await EnsureLoadedAsync();
    private void View_Detached(object? sender, VisualTreeAttachmentEventArgs e) => EndPan();
    private void GraphChanged(object? sender, EventArgs e) => RenderGraph();

    private void RenderGraph()
    {
        DiagramCanvas.Children.Clear();
        var graph = ViewModel.Graph;
        DiagramCanvas.Width = graph?.Width ?? 0;
        DiagramCanvas.Height = graph?.Height ?? 0;
        if (graph == null || _disposed)
            return;

        var nodes = graph.Nodes.ToDictionary(node => node.Project.Reference.Key, StringComparer.OrdinalIgnoreCase);
        foreach (var edge in graph.Edges)
            DrawEdge(nodes[edge.ParentKey], nodes[edge.ChildKey]);

        var template = (IDataTemplate)Resources["FlowCard"]!;
        foreach (var node in ViewModel.Nodes)
        {
            var card = template.Build(node)!;
            card.DataContext = node;
            Canvas.SetLeft(card, node.X);
            Canvas.SetTop(card, node.Y);
            DiagramCanvas.Children.Add(card);
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (_disposed || !ReferenceEquals(graph, ViewModel.Graph))
                return;

            var root = graph.Nodes[0];
            DiagramScroll.Offset = new Vector(
                Math.Max(0, root.X + SubFlowGraph.CardWidth / 2 - DiagramScroll.Viewport.Width / 2),
                Math.Max(0, root.Y + SubFlowGraph.CardHeight / 2 - DiagramScroll.Viewport.Height / 2));
        }, DispatcherPriority.Loaded);
    }

    private void DrawEdge(SubFlowGraphNode parent, SubFlowGraphNode child)
    {
        var start = new Point(parent.X + SubFlowGraph.CardWidth / 2, parent.Y + SubFlowGraph.CardHeight);
        var end = new Point(child.X + SubFlowGraph.CardWidth / 2, child.Y);
        var middle = (start.Y + end.Y) / 2;
        var brush = new SolidColorBrush(Color.FromRgb(131, 113, 157));
        DiagramCanvas.Children.Add(new global::Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse(FormattableString.Invariant($"M {start.X},{start.Y} C {start.X},{middle} {end.X},{middle} {end.X},{end.Y}")),
            Stroke = brush,
            StrokeThickness = 1.5
        });
        DiagramCanvas.Children.Add(new global::Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse(FormattableString.Invariant($"M {end.X},{end.Y} L {end.X - 5},{end.Y - 9} L {end.X + 5},{end.Y - 9} Z")),
            Fill = brush
        });
        var label = new TextBlock { Text = SubFlowNodeViewModel.Text("Subflow"), FontSize = 10, Foreground = brush };
        Canvas.SetLeft(label, (start.X + end.X) / 2 + 5);
        Canvas.SetTop(label, middle - 15);
        DiagramCanvas.Children.Add(label);
    }

    private void Diagram_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(DiagramCanvas).Properties.IsMiddleButtonPressed)
            return;

        _panStart = e.GetPosition(DiagramScroll);
        _panOffset = DiagramScroll.Offset;
        _panPointer = e.Pointer;
        e.Pointer.Capture(DiagramCanvas);
        DiagramCanvas.Cursor = new Cursor(StandardCursorType.SizeAll);
        e.Handled = true;
    }

    private void Diagram_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (_panPointer == null)
            return;

        if (!e.GetCurrentPoint(DiagramCanvas).Properties.IsMiddleButtonPressed)
        {
            EndPan();
            return;
        }

        DiagramScroll.Offset = _panOffset - (e.GetPosition(DiagramScroll) - _panStart);
        e.Handled = true;
    }

    private void Diagram_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton != MouseButton.Middle)
            return;

        EndPan();
        e.Handled = true;
    }

    private void Diagram_PointerCaptureLost(object? sender, PointerCaptureLostEventArgs e) => EndPan();

    private void EndPan()
    {
        var pointer = _panPointer;
        _panPointer = null;
        DiagramCanvas.Cursor = null;
        pointer?.Capture(null);
    }

    private async void Open_Click(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if ((sender as Control)?.DataContext is SubFlowNodeViewModel node)
            await OpenAsync(node);
    }

    private async void Header_DoubleTapped(object? sender, TappedEventArgs e)
    {
        e.Handled = true;
        if ((sender as Control)?.DataContext is SubFlowNodeViewModel node)
            await OpenAsync(node);
    }

    private async Task OpenAsync(SubFlowNodeViewModel node)
    {
        if (!node.CanOpen || OpenProject == null)
            return;

        try
        {
            await OpenProject(node.Node.Project);
        }
        catch (Exception exception)
        {
            await ShowActionErrorAsync("Failed to open a project from the subflow diagram.", exception);
        }
    }

    private void Description_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton != MouseButton.Left)
            return;

        var node = (sender as Control)?.DataContext as SubFlowNodeViewModel;
        if (node?.CanRead == true)
            ShowDescription?.Invoke(node.Node.Project.Description);

        e.Handled = true;
    }

    private async void Notice_Click(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        var node = (sender as Control)?.DataContext as SubFlowNodeViewModel;
        if (node == null || !node.CanRead)
            return;

        try
        {
            var project = await ViewModel.LoadNoticeAsync(node);
            if (!_disposed)
                ShowNotice?.Invoke(project);
        }
        catch (Exception exception)
        {
            await ShowActionErrorAsync("Failed to open a subflow project notice.", exception);
        }
    }

    private async Task ShowActionErrorAsync(string message, Exception exception)
    {
        FlowBloxLogManager.Instance.GetLogger().Error(message, exception);
        var messages = FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>();
        if (!_disposed && messages != null)
            await messages.ShowMessageBoxAsync(SubFlowNodeViewModel.Text("ProjectActionError"), ViewModel.Title, FlowBloxMessageBoxTypes.Error);
    }

    public void Dispose()
    {
        _disposed = true;
        EndPan();
        ViewModel.GraphChanged -= GraphChanged;
        ViewModel.SetProject(null);
    }
}
