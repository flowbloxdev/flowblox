using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;

namespace FlowBlox.UICore.Avalonia.Factory.PropertyView.Colorizer;

/// <summary>
/// Retains the existing subdued foreground when the document displays its fallback value.
/// </summary>
public sealed class DefaultValueColorizer(Func<string?> getDefaultValue) : DocumentColorizingTransformer
{
    protected override void ColorizeLine(DocumentLine line)
    {
        var value = getDefaultValue();
        if (!string.IsNullOrEmpty(value) && string.Equals(CurrentContext.Document.Text, value, StringComparison.Ordinal))
            ChangeLinePart(line.Offset, line.EndOffset, element => element.TextRunProperties.SetForegroundBrush(Brushes.SlateGray));
    }
}
