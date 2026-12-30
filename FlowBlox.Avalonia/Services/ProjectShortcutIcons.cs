using Avalonia;
using Avalonia.Media;
using FlowBlox.Core;
using FlowBlox.UICore.Avalonia.Utilities;

namespace FlowBlox.AvaloniaDesktop.Services;

internal static class ProjectShortcutIcons
{
    private static readonly Color ExecutionColor = Color.FromRgb(0x78, 0xB7, 0xC6);

    // The project SVG wraps its MDI path in a blue group rotated around the 24x24 viewport center.
    public static IImage Project { get; } = Create(FlowBloxIcons.project, Color.FromRgb(0x21, 0x96, 0xF3), -90);
    public static IImage OpenProject => Project;
    public static IImage Execution { get; } = Create(FlowBloxIcons.cog_play_outline, ExecutionColor);
    public static IImage ViewExecution { get; } = Create(FlowBloxIcons.file_eye_outline, ExecutionColor);
    public static IImage MoreActions { get; } = Create(FlowBloxIcons.dots_horizontal, Color.FromRgb(0xF5, 0xF5, 0xF5));
    public static IImage ClearList { get; } = Create(FlowBloxIcons.delete, Color.FromRgb(0xD9, 0x88, 0x7E));
    public static IImage Hide { get; } = Create(FlowBloxIcons.eye_off_outline, Color.FromRgb(0xC5, 0xCA, 0xD1));
    public static IImage Dashboard { get; } = Create(FlowBloxIcons.cog_outline, Color.FromRgb(0xF5, 0xF5, 0xF5));

    private static IImage Create(byte[] svg, Color color, double rotation = 0)
    {
        var geometry = SvgIconGeometry.Parse(svg);
        if (rotation != 0)
            geometry.Transform = new RotateTransform(rotation, 12, 12);

        // Keep the original MDI viewport, including its padding. Rasterize only at the final display size/DPI.
        return new DrawingImage
        {
            Viewbox = new Rect(0, 0, 24, 24),
            Drawing = new GeometryDrawing
            {
                Geometry = geometry,
                Brush = new SolidColorBrush(color)
            }
        };
    }
}
