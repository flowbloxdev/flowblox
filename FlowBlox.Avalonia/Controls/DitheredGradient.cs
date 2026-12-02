using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace FlowBlox.AvaloniaDesktop.Controls;

/// <summary>
/// Renders a gradient with Skia dithering at the final display resolution.
/// </summary>
public sealed class DitheredGradient : Control
{
    public static readonly StyledProperty<GradientBrush> BrushProperty =
        AvaloniaProperty.Register<DitheredGradient, GradientBrush>(nameof(Brush));
    public static readonly StyledProperty<GradientBrush> FirstAccentProperty =
        AvaloniaProperty.Register<DitheredGradient, GradientBrush>(nameof(FirstAccent));
    public static readonly StyledProperty<GradientBrush> SecondAccentProperty =
        AvaloniaProperty.Register<DitheredGradient, GradientBrush>(nameof(SecondAccent));

    static DitheredGradient()
    {
        AffectsRender<DitheredGradient>(BrushProperty, FirstAccentProperty, SecondAccentProperty);
    }

    public DitheredGradient()
    {
        IsHitTestVisible = false;
    }

    public GradientBrush Brush
    {
        get => GetValue(BrushProperty);
        set => SetValue(BrushProperty, value);
    }

    public GradientBrush FirstAccent
    {
        get => GetValue(FirstAccentProperty);
        set => SetValue(FirstAccentProperty, value);
    }

    public GradientBrush SecondAccent
    {
        get => GetValue(SecondAccentProperty);
        set => SetValue(SecondAccentProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Brush == null || Bounds.Width <= 0 || Bounds.Height <= 0)
            return;

        var layers = new[] { Brush, FirstAccent, SecondAccent }
            .Where(brush => brush != null)
            .ToArray();
        var bounds = new Rect(Bounds.Size);
        foreach (var layer in layers)
            context.DrawRectangle(layer, null, bounds);

        // The opaque dithered result replaces the normal drawing. Keep that drawing as the
        // fallback for other backends or unsupported brush features, without double-blending transparency.
        if (Brush.Opacity == 1 && Brush.GradientStops.All(stop => stop.Color.A == 255))
            context.Custom(new DitheredGradientDrawOperation(bounds, layers));
    }
}
