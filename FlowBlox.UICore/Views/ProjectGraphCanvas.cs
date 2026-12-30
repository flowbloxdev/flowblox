using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using FlowBlox.UICore.Shared.Models;
using FlowBlox.UICore.Shared.Utilities;
using FlowBlox.UICore.ViewModels.ProjectPanel;

namespace FlowBlox.UICore.Avalonia.Views;

/// <summary>
/// Renders the graph background and connections while native controls render the cards.
/// </summary>
public sealed class ProjectGraphCanvas : Canvas, IDisposable
{
    private readonly Dictionary<FlowBlockNodeViewModel, FlowBlockCard> _cards = new();
    private readonly HashSet<FlowBlockArrowViewModel> _arrows = new();
    private ProjectPanelViewModel? _model;
    private readonly ProjectGraphDrawing _drawing;

    public GraphRect? SelectionRectangle { get; set; }
    public Point? PreviewStart { get; set; }
    public Point? PreviewEnd { get; set; }
    public bool PreviewIsIteration { get; set; }
    public bool PreviewIsBlocked { get; set; }
    public IReadOnlyDictionary<FlowBlockNodeViewModel, FlowBlockCard> Cards => _cards;

    public ProjectGraphCanvas()
    {
        Focusable = true;
        Background = Brush.Parse("#050505");
        _drawing = new ProjectGraphDrawing(this) { IsHitTestVisible = false };
        Children.Add(_drawing);
    }

    public void Initialize(ProjectPanelViewModel model)
    {
        _model = model;
        model.Nodes.CollectionChanged += Nodes_Changed;
        model.Arrows.CollectionChanged += Arrows_Changed;
        model.PropertyChanged += Model_Changed;
        SynchronizeCards();
        SynchronizeArrows();
        UpdateExtent();
    }

    private void Nodes_Changed(object? sender, NotifyCollectionChangedEventArgs e) => SynchronizeCards();

    private void Arrows_Changed(object? sender, NotifyCollectionChangedEventArgs e) => SynchronizeArrows();

    private void Model_Changed(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ProjectPanelViewModel.CanvasWidth) or nameof(ProjectPanelViewModel.CanvasHeight))
            UpdateExtent();
    }

    private void UpdateExtent()
    {
        Width = _model!.CanvasWidth;
        Height = _model.CanvasHeight;
        _drawing.Width = Width;
        _drawing.Height = Height;
    }

    private void SynchronizeCards()
    {
        foreach (var removed in _cards.Keys.Except(_model!.Nodes).ToArray())
        {
            removed.PropertyChanged -= Node_Changed;
            Children.Remove(_cards[removed]);
            _cards.Remove(removed);
        }
        foreach (var node in _model.Nodes)
        {
            if (_cards.ContainsKey(node))
                continue;

            var card = new FlowBlockCard(node, _model);
            _cards.Add(node, card);
            Children.Add(card);
            node.PropertyChanged += Node_Changed;
            PositionCard(node);
        }
        InvalidateGraph();
    }

    private void PositionCard(FlowBlockNodeViewModel node)
    {
        SetLeft(_cards[node], node.X);
        SetTop(_cards[node], node.Y);
    }

    private void Node_Changed(object? sender, PropertyChangedEventArgs e)
    {
        var node = (FlowBlockNodeViewModel)sender!;
        if (e.PropertyName is nameof(FlowBlockNodeViewModel.X) or nameof(FlowBlockNodeViewModel.Y))
            PositionCard(node);
        InvalidateGraph();
    }

    private void SynchronizeArrows()
    {
        foreach (var arrow in _arrows)
            arrow.PropertyChanged -= Arrow_Changed;
        _arrows.Clear();
        foreach (var arrow in _model!.Arrows)
        {
            _arrows.Add(arrow);
            arrow.PropertyChanged += Arrow_Changed;
        }
        InvalidateGraph();
    }

    private void Arrow_Changed(object? sender, PropertyChangedEventArgs e) => InvalidateGraph();

    public void InvalidateGraph() => _drawing.InvalidateVisual();

    internal void RenderGraph(DrawingContext context)
    {
        var gridPen = new Pen(Brush.Parse("#202020"), 1);
        for (var x = 0d; x <= Bounds.Width; x += 19.2)
            context.DrawLine(gridPen, new Point(x, 0), new Point(x, Bounds.Height));
        for (var y = 0d; y <= Bounds.Height; y += 19.2)
            context.DrawLine(gridPen, new Point(0, y), new Point(Bounds.Width, y));

        foreach (var arrow in _arrows)
        {
            var brush = Brush.Parse(arrow.IsSelected ? "#4682B4" : arrow.Kind switch
            {
                "iteration" => "#9370DB",
                "recursive" => "#DAA520",
                _ => "#FFF0F5"
            });
            var dash = arrow.Kind switch
            {
                "iteration" => new DashStyle(new double[] { 5, 4 }, 0),
                "recursive" => new DashStyle(new double[] { 6, 6 }, 0),
                _ => null
            };
            var start = new Point(arrow.X1, arrow.Y1);
            var end = new Point(arrow.X2, arrow.Y2);
            context.DrawLine(new Pen(brush, arrow.IsSelected ? 3 : 2, dash), start, end);
            context.DrawEllipse(brush, null, start, 3.5, 3.5);
            DrawArrowHead(context, brush, arrow.ArrowHeadPoints);
            if (!string.IsNullOrWhiteSpace(arrow.Label))
            {
                var text = new FormattedText(arrow.Label, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    Typeface.Default, 11, brush);
                context.DrawText(text, new Point(arrow.LabelX, arrow.LabelY));
            }
        }
        if (PreviewStart.HasValue && PreviewEnd.HasValue)
        {
            var start = PreviewStart.Value;
            var end = PreviewEnd.Value;
            var brush = PreviewIsBlocked ? Brushes.IndianRed : PreviewIsIteration ? Brushes.MediumPurple : Brushes.CadetBlue;
            context.DrawLine(new Pen(brush, 2), start, end);
            context.DrawEllipse(brush, null, start, 3.5, 3.5);
            DrawArrowHead(context, brush, GraphGeometry.CreateArrowHeadPoints(new GraphPoint(start.X, start.Y), new GraphPoint(end.X, end.Y)));
        }
        if (SelectionRectangle != null)
        {
            var area = SelectionRectangle;
            context.DrawRectangle(Brush.Parse("#144B7C7C"), new Pen(Brushes.CadetBlue, 2, new DashStyle(new double[] { 5, 2 }, 0)),
                new Rect(area.X, area.Y, area.Width, area.Height));
        }
    }

    private static void DrawArrowHead(DrawingContext context, IBrush brush, IReadOnlyList<GraphPoint> points)
    {
        var geometry = new StreamGeometry();
        using (var path = geometry.Open())
        {
            path.BeginFigure(new Point(points[0].X, points[0].Y), true);
            path.LineTo(new Point(points[1].X, points[1].Y));
            path.LineTo(new Point(points[2].X, points[2].Y));
            path.EndFigure(true);
        }
        context.DrawGeometry(brush, null, geometry);
    }

    public FlowBlockArrowViewModel? HitArrow(Point position) => _arrows.FirstOrDefault(arrow => DistanceToArrow(arrow, position) <= 8);

    private static double DistanceToArrow(FlowBlockArrowViewModel arrow, Point point)
    {
        var dx = arrow.X2 - arrow.X1;
        var dy = arrow.Y2 - arrow.Y1;
        var lengthSquared = dx * dx + dy * dy;
        var projection = lengthSquared <= 0.001 ? 0 : Math.Clamp(((point.X - arrow.X1) * dx + (point.Y - arrow.Y1) * dy) / lengthSquared, 0, 1);
        var x = point.X - (arrow.X1 + projection * dx);
        var y = point.Y - (arrow.Y1 + projection * dy);
        return Math.Sqrt(x * x + y * y);
    }

    public void Dispose()
    {
        if (_model == null)
            return;
        _model.Nodes.CollectionChanged -= Nodes_Changed;
        _model.Arrows.CollectionChanged -= Arrows_Changed;
        _model.PropertyChanged -= Model_Changed;
        foreach (var node in _cards.Keys)
            node.PropertyChanged -= Node_Changed;
        foreach (var arrow in _arrows)
            arrow.PropertyChanged -= Arrow_Changed;
        _cards.Clear();
        _arrows.Clear();
        Children.Clear();
        _model = null;
    }
}
