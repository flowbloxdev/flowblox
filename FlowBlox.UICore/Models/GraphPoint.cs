namespace FlowBlox.UICore.Shared.Models;

/// <summary>
/// Stores graph coordinates in model units without a desktop framework dependency.
/// </summary>
public sealed class GraphPoint(double x, double y)
{
    public double X { get; } = x;
    public double Y { get; } = y;
}
