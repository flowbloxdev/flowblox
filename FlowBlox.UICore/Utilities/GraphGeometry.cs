using FlowBlox.UICore.Shared.Models;

namespace FlowBlox.UICore.Shared.Utilities;

/// <summary>
/// Clips offset connections to card edges and calculates their arrowheads in graph units.
/// </summary>
public static class GraphGeometry
{
    public static (GraphPoint Start, GraphPoint End) GetConnectionEndpoints(GraphRect from, GraphRect to, double offset)
    {
        var fromCenter = new GraphPoint(from.X + from.Width / 2, from.Y + from.Height / 2);
        var toCenter = new GraphPoint(to.X + to.Width / 2, to.Y + to.Height / 2);
        var displacement = GetPerpendicularOffset(fromCenter, toCenter, offset);
        var scale = Math.Min(GetOffsetScale(from, displacement), GetOffsetScale(to, displacement));
        var fromOrigin = new GraphPoint(fromCenter.X + displacement.X * scale, fromCenter.Y + displacement.Y * scale);
        var toOrigin = new GraphPoint(toCenter.X + displacement.X * scale, toCenter.Y + displacement.Y * scale);
        return (GetEdgePoint(from, fromOrigin, toOrigin), GetEdgePoint(to, toOrigin, fromOrigin));
    }

    private static double GetOffsetScale(GraphRect bounds, GraphPoint displacement)
    {
        var scale = 1d;
        if (Math.Abs(displacement.X) > 0.001)
            scale = Math.Min(scale, Math.Max(0, bounds.Width / 2 - 0.5) / Math.Abs(displacement.X));
        if (Math.Abs(displacement.Y) > 0.001)
            scale = Math.Min(scale, Math.Max(0, bounds.Height / 2 - 0.5) / Math.Abs(displacement.Y));
        return scale;
    }

    public static GraphPoint GetEdgePoint(GraphRect bounds, GraphPoint center, GraphPoint other)
    {
        var dx = other.X - center.X;
        var dy = other.Y - center.Y;
        if (Math.Abs(dx) < 0.001 && Math.Abs(dy) < 0.001)
            return center;

        var tx = dx > 0 ? (bounds.Right - center.X) / dx : (bounds.Left - center.X) / dx;
        var ty = dy > 0 ? (bounds.Bottom - center.Y) / dy : (bounds.Top - center.Y) / dy;
        var t = Math.Min(Math.Abs(tx), Math.Abs(ty));
        return new GraphPoint(center.X + dx * t, center.Y + dy * t);
    }

    public static IReadOnlyList<GraphPoint> CreateArrowHeadPoints(GraphPoint start, GraphPoint end, double length = 11, double width = 5)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var lineLength = Math.Sqrt(dx * dx + dy * dy);
        if (lineLength < 0.001)
            return new[] { end, end, end };

        var ux = dx / lineLength;
        var uy = dy / lineLength;
        var baseX = end.X - ux * length;
        var baseY = end.Y - uy * length;
        return new[]
        {
            end,
            new GraphPoint(baseX - uy * width, baseY + ux * width),
            new GraphPoint(baseX + uy * width, baseY - ux * width)
        };
    }

    public static GraphPoint GetPerpendicularOffset(GraphPoint start, GraphPoint end, double offset)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (Math.Abs(offset) < 0.001 || length < 0.001)
            return new GraphPoint(0, 0);

        return new GraphPoint(-dy / length * offset, dx / length * offset);
    }
}
