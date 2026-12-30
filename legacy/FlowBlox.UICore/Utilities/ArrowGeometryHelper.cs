using System.Windows;
using System.Windows.Media;
using FlowBlox.UICore.Shared.Models;
using FlowBlox.UICore.Shared.Utilities;

namespace FlowBlox.UICore.Utilities;

/// <summary>
/// Adapts the retained WPF canvas to the single shared connection geometry implementation.
/// </summary>
public static class ArrowGeometryHelper
{
    public static (Point Start, Point End) GetConnectionEndpoints(Rect from, Rect to, double offset)
    {
        var result = GraphGeometry.GetConnectionEndpoints(ToGraph(from), ToGraph(to), offset);
        return (ToWpf(result.Start), ToWpf(result.End));
    }

    public static Point GetEdgePoint(Rect bounds, Point center, Point other) =>
        ToWpf(GraphGeometry.GetEdgePoint(ToGraph(bounds), ToGraph(center), ToGraph(other)));

    public static PointCollection CreateArrowHeadPoints(Point start, Point end, double length = 11, double width = 5) =>
        new(GraphGeometry.CreateArrowHeadPoints(ToGraph(start), ToGraph(end), length, width).Select(ToWpf));

    public static Vector GetPerpendicularOffset(Point start, Point end, double offset)
    {
        var result = GraphGeometry.GetPerpendicularOffset(ToGraph(start), ToGraph(end), offset);
        return new Vector(result.X, result.Y);
    }

    private static GraphPoint ToGraph(Point point) => new(point.X, point.Y);
    private static GraphRect ToGraph(Rect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);
    private static Point ToWpf(GraphPoint point) => new(point.X, point.Y);
}
