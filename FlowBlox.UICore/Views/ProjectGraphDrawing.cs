using Avalonia.Controls;
using Avalonia.Media;

namespace FlowBlox.UICore.Avalonia.Views;

/// <summary>
/// Separates custom drawing from Avalonia's sealed Panel renderer.
/// </summary>
internal sealed class ProjectGraphDrawing(ProjectGraphCanvas graph) : Control
{
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        graph.RenderGraph(context);
    }
}
