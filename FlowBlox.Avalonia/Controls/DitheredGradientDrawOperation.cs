using System;
using Avalonia;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;

namespace FlowBlox.AvaloniaDesktop.Controls;

internal sealed class DitheredGradientDrawOperation : ICustomDrawOperation
{
    private readonly SKShader _shader;

    public DitheredGradientDrawOperation(Rect bounds, GradientBrush[] brushes)
    {
        Bounds = bounds;
        // Capture geometry on the UI thread, before Avalonia's immutable radial conversion can
        // replace RadiusY with RadiusX. Only the resulting immutable Skia shader crosses threads.
        _shader = CreateCompositeShader(brushes);
    }

    public Rect Bounds { get; }

    public bool HitTest(Point point) => false;

    public bool Equals(ICustomDrawOperation other)
    {
        return ReferenceEquals(this, other);
    }

    public void Dispose()
    {
        _shader?.Dispose();
    }

    public void Render(ImmediateDrawingContext context)
    {
        var feature = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
        if (feature == null || _shader == null)
            return;

        using var lease = feature.Lease();
        using var paint = new SKPaint
        {
            Shader = _shader,
            IsDither = true
        };
        lease.SkCanvas.DrawRect(SKRect.Create((float)Bounds.Width, (float)Bounds.Height), paint);
    }

    private SKShader CreateCompositeShader(GradientBrush[] brushes)
    {
        var composite = CreateShader(brushes[0]);
        for (var index = 1; index < brushes.Length && composite != null; index++)
        {
            using var layer = CreateShader(brushes[index]);
            if (layer == null)
            {
                composite.Dispose();
                return null;
            }

            var combined = SKShader.CreateCompose(composite, layer, SKBlendMode.SrcOver);
            composite.Dispose();
            composite = combined;
        }
        return composite;
    }

    private SKShader CreateShader(GradientBrush brush)
    {
        var gradient = brush as IGradientBrush;
        if (gradient == null || gradient.GradientStops.Count < 2 || brush.Transform != null)
            return null;

        var colors = new SKColor[gradient.GradientStops.Count];
        var offsets = new float[colors.Length];
        for (var index = 0; index < colors.Length; index++)
        {
            var stop = gradient.GradientStops[index];
            var color = stop.Color;
            colors[index] = new SKColor(color.R, color.G, color.B, (byte)Math.Round(color.A * brush.Opacity));
            offsets[index] = (float)stop.Offset;
        }

        var tileMode = gradient.SpreadMethod switch
        {
            GradientSpreadMethod.Repeat => SKShaderTileMode.Repeat,
            GradientSpreadMethod.Reflect => SKShaderTileMode.Mirror,
            _ => SKShaderTileMode.Clamp
        };
        var linear = gradient as ILinearGradientBrush;
        if (linear != null)
        {
            var start = linear.StartPoint.ToPixels(Bounds.Size);
            var end = linear.EndPoint.ToPixels(Bounds.Size);
            return SKShader.CreateLinearGradient(
                new SKPoint((float)start.X, (float)start.Y),
                new SKPoint((float)end.X, (float)end.Y),
                colors,
                offsets,
                tileMode);
        }

        var radial = gradient as IRadialGradientBrush;
        if (radial == null || radial.Center != radial.GradientOrigin)
            return null;

        var radiusX = (float)radial.RadiusX.ToValue(Bounds.Width);
        var radiusY = (float)radial.RadiusY.ToValue(Bounds.Height);
        if (radiusX <= 0 || radiusY <= 0)
            return null;

        var center = radial.Center.ToPixels(Bounds.Size);
        var yScale = radiusY / radiusX;
        return SKShader.CreateRadialGradient(
            new SKPoint((float)center.X, (float)center.Y / yScale),
            radiusX,
            colors,
            offsets,
            tileMode,
            SKMatrix.CreateScale(1, yScale));
    }
}
