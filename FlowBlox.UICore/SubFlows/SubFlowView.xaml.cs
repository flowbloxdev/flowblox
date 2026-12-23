using FlowBlox.Core.Util.Projects.SubFlows;
using FlowBlox.Core.Logging;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.Project;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Views;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace FlowBlox.UICore.SubFlows;

public partial class SubFlowView : UserControl
{
    private bool _isPanning;
    private Point _panStart;
    private double _panHorizontalOffset;
    private double _panVerticalOffset;
    private Cursor? _panCursor;

    public SubFlowViewModel ViewModel { get; } = new();
    public Func<bool>? CanLoad { get; set; }
    public Func<SubFlowProject, Task>? OpenProject { get; set; }
    public Action<Window>? ShowWindow { get; set; }

    public SubFlowView()
    {
        InitializeComponent();
        DataContext = ViewModel;
        ViewModel.GraphChanged += (_, _) => RenderGraph();
        Loaded += async (_, _) => await EnsureLoadedAsync();
        IsVisibleChanged += async (_, _) => await EnsureLoadedAsync();
        Unloaded += (_, _) => EndPan();
    }

    public void SetProject(FlowBloxProject? project)
    {
        if (ViewModel.Project is { } previous)
            previous.State.LocalSaved -= ProjectSaved;
        ViewModel.SetProject(project);
        if (project != null)
            project.State.LocalSaved += ProjectSaved;
        _ = EnsureLoadedAsync();
    }

    public void SetProjectSpace(SubFlowReference? reference)
    {
        if (ViewModel.Project is { } previous)
            previous.State.LocalSaved -= ProjectSaved;
        ViewModel.SetProjectSpace(reference);
        _ = EnsureLoadedAsync();
    }

    public Task EnsureLoadedAsync() => (CanLoad?.Invoke() ?? IsVisible) ? ViewModel.LoadAsync() : Task.CompletedTask;

    private void ProjectSaved(object? sender, EventArgs e)
    {
        var project = ViewModel.Project;
        if (project == null || !ReferenceEquals(sender, project.State))
            return;

        Dispatcher.InvokeAsync(async () =>
        {
            if (!ReferenceEquals(ViewModel.Project, project))
                return;

            if (!string.IsNullOrWhiteSpace(project.ProjectFilePath))
                SubFlowGraphCache.Instance.InvalidateLocalProject(project.ProjectFilePath);
            ViewModel.SetProject(project);
            await EnsureLoadedAsync();
        });
    }

    private void Diagram_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Middle)
            return;

        _panStart = e.GetPosition(DiagramScroll);
        _panHorizontalOffset = DiagramScroll.HorizontalOffset;
        _panVerticalOffset = DiagramScroll.VerticalOffset;
        if (!DiagramScroll.CaptureMouse())
            return;

        _panCursor = DiagramScroll.Cursor;
        _isPanning = true;
        DiagramScroll.Cursor = Cursors.SizeAll;
        e.Handled = true;
    }

    private void Diagram_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isPanning)
            return;
        if (e.MiddleButton != MouseButtonState.Pressed)
        {
            EndPan();
            return;
        }

        var delta = e.GetPosition(DiagramScroll) - _panStart;
        DiagramScroll.ScrollToHorizontalOffset(_panHorizontalOffset - delta.X);
        DiagramScroll.ScrollToVerticalOffset(_panVerticalOffset - delta.Y);
        e.Handled = true;
    }

    private void Diagram_PreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isPanning || e.ChangedButton != MouseButton.Middle)
            return;

        EndPan();
        e.Handled = true;
    }

    private void Diagram_LostMouseCapture(object sender, MouseEventArgs e) => EndPan();

    private void EndPan()
    {
        if (!_isPanning)
            return;

        _isPanning = false;
        DiagramScroll.Cursor = _panCursor;
        DiagramScroll.ReleaseMouseCapture();
    }

    private void RenderGraph()
    {
        DiagramCanvas.Children.Clear();
        var graph = ViewModel.Graph;
        DiagramCanvas.Width = graph?.Width ?? 0;
        DiagramCanvas.Height = graph?.Height ?? 0;
        if (graph == null)
            return;

        var nodes = graph.Nodes.ToDictionary(node => node.Project.Reference.Key, StringComparer.OrdinalIgnoreCase);
        foreach (var edges in graph.Edges.GroupBy(edge => (edge.ParentKey, edge.ChildKey)))
            DrawEdge(nodes[edges.Key.ParentKey], nodes[edges.Key.ChildKey], edges.Select(edge => edge.Call).ToArray());

        foreach (var node in ViewModel.Nodes)
        {
            var card = new ContentPresenter { Content = node, ContentTemplate = (DataTemplate)Resources["FlowCard"] };
            Canvas.SetLeft(card, node.X);
            Canvas.SetTop(card, node.Y);
            DiagramCanvas.Children.Add(card);
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            var root = graph.Nodes[0];
            DiagramScroll.ScrollToHorizontalOffset(root.X + SubFlowGraph.CardWidth / 2 - DiagramScroll.ViewportWidth / 2);
            DiagramScroll.ScrollToVerticalOffset(root.Y + SubFlowGraph.CardHeight / 2 - DiagramScroll.ViewportHeight / 2);
        }));
    }

    private void DrawEdge(SubFlowGraphNode parent, SubFlowGraphNode child, IReadOnlyList<SubFlowReference> calls)
    {
        var start = new Point(parent.X + SubFlowGraph.CardWidth / 2, parent.Y + SubFlowGraph.CardHeight);
        var end = new Point(child.X + SubFlowGraph.CardWidth / 2, child.Y);
        var middle = (start.Y + end.Y) / 2;
        var figure = new PathFigure { StartPoint = start };
        figure.Segments.Add(new BezierSegment(new Point(start.X, middle), new Point(end.X, middle), end, true));
        var brush = new SolidColorBrush(Color.FromRgb(131, 113, 157));
        DiagramCanvas.Children.Add(new Path { Data = new PathGeometry([figure]), Stroke = brush, StrokeThickness = 1.5 });
        DiagramCanvas.Children.Add(new Polygon
        {
            Points = new PointCollection([end, new Point(end.X - 5, end.Y - 9), new Point(end.X + 5, end.Y - 9)]), Fill = brush
        });
        var singleCall = calls.Count == 1 ? calls[0] : null;
        var label = new StackPanel
        {
            ToolTip = string.Join(Environment.NewLine + Environment.NewLine, calls.Select(SubFlowVersionRow.CallTooltip)),
            MaxWidth = SubFlowGraph.CardWidth / 2
        };
        label.Children.Add(new TextBlock
        {
            Text = singleCall != null
                ? SubFlowVersionRow.CallTitle(singleCall)
                : string.Format(SubFlowNodeViewModel.Text("VersionOverridesCallCount"), calls.Count),
            FontSize = 10,
            Foreground = brush,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        if (singleCall != null && SubFlowVersionRow.EffectiveSourceText(singleCall) is string source)
        {
            var status = new TextBlock
            {
                Text = source,
                FontSize = 10,
                FontStyle = FontStyles.Italic,
                Foreground = brush,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            if (singleCall.Override != null)
                status.SetResourceReference(TextBlock.ForegroundProperty, "FlowBlox.Brush.Notification.Warning.Text");
            label.Children.Add(status);
        }

        Canvas.SetLeft(label, (start.X + end.X) / 2 + 5);
        Canvas.SetTop(label, middle - 15);
        DiagramCanvas.Children.Add(label);
    }

    private async void Open_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is FrameworkElement element && element.DataContext is SubFlowNodeViewModel node)
            await OpenAsync(node);
    }

    private async void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 2)
            return;

        e.Handled = true;
        if (sender is FrameworkElement element && element.DataContext is SubFlowNodeViewModel node)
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
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to open a project from the subflow diagram.", exception);
            ShowActionError();
        }
    }

    private void Description_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 1)
            return;
        e.Handled = true;
        if (sender is FrameworkElement element && element.DataContext is SubFlowNodeViewModel node && node.CanRead)
            Show(new EditContentView(node.Node.Project.Description, isReadOnly: true));
    }

    private async void Notice_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not FrameworkElement element || element.DataContext is not SubFlowNodeViewModel node)
            return;
        try
        {
            var project = await ViewModel.LoadNoticeAsync(node);
            Show(new ProjectNoticeWindow(project));
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to open a subflow project notice.", exception);
            ShowActionError();
        }
    }

    private void ShowActionError() => FlowBloxServiceLocator.Instance
        .GetService<IFlowBloxMessageBoxService>()
        .ShowMessageBox(SubFlowNodeViewModel.Text("ProjectActionError"), ViewModel.Title, FlowBloxMessageBoxTypes.Error);

    private void Show(Window window)
    {
        if (ShowWindow != null)
            ShowWindow(window);
        else
        {
            window.Owner = Window.GetWindow(this);
            window.ShowDialog();
        }
    }
}
