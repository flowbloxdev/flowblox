using Avalonia;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Rendering;

namespace FlowBlox.UICore.Avalonia.Rendering;

/// <summary>
/// Ports the continuation marker without marking explicit document line breaks.
/// </summary>
public sealed class SoftWrapContinuationRenderer(TextEditor editor) : IBackgroundRenderer
{
    private static readonly Geometry Arrow = Geometry.Parse("M1,-3 L1,0 L9,0 M6,-3 L9,0 L6,3");
    public KnownLayer Layer => KnownLayer.Background;

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (!textView.VisualLinesValid || !editor.WordWrap)
            return;
        var pen = new Pen(editor.Foreground, 0.75);
        using var opacity = drawingContext.PushOpacity(0.45);
        foreach (var visualLine in textView.VisualLines)
        {
            for (var index = 1; index < visualLine.TextLines.Count; index++)
            {
                var line = visualLine.TextLines[index];
                var start = visualLine.GetTextLineVisualStartColumn(line);
                var x = visualLine.GetTextLineVisualXPosition(line, start) - textView.HorizontalOffset - 12;
                var y = visualLine.GetTextLineVisualYPosition(line, VisualYPosition.TextMiddle) - textView.VerticalOffset;
                using (drawingContext.PushTransform(Matrix.CreateTranslation(x, y)))
                    drawingContext.DrawGeometry(null, pen, Arrow);
            }
        }
    }
}
