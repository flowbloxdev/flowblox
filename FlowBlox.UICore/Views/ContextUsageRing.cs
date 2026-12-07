using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FlowBlox.UICore.Views;

public sealed class ContextUsageRing : Control
{
    public static readonly DependencyProperty PercentageProperty = DependencyProperty.Register(
        nameof(Percentage),
        typeof(double),
        typeof(ContextUsageRing),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Percentage
    {
        get => (double)GetValue(PercentageProperty);
        set => SetValue(PercentageProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));

        const double strokeThickness = 2d;
        var radius = (Math.Min(ActualWidth, ActualHeight) - strokeThickness) / 2d;
        if (radius <= 0)
            return;

        var center = new Point(ActualWidth / 2d, ActualHeight / 2d);
        drawingContext.DrawEllipse(null, new Pen(Background, strokeThickness), center, radius, radius);
        var percentage = double.IsFinite(Percentage) ? Math.Clamp(Percentage, 0d, 100d) : 0d;
        if (percentage <= 0)
            return;

        var progressPen = new Pen(Foreground, strokeThickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        if (percentage >= 100)
        {
            drawingContext.DrawEllipse(null, progressPen, center, radius, radius);
            return;
        }

        var angle = percentage / 100d * Math.PI * 2d;
        var endpoint = new Point(center.X + radius * Math.Sin(angle), center.Y - radius * Math.Cos(angle));
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(new Point(center.X, center.Y - radius), false, false);
            context.ArcTo(endpoint, new Size(radius, radius), 0, percentage > 50d, SweepDirection.Clockwise, true, false);
        }
        geometry.Freeze();
        drawingContext.DrawGeometry(null, progressPen, geometry);
    }
}
