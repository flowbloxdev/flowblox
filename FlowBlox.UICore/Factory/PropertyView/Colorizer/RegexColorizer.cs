using System.Text.RegularExpressions;
using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;

namespace FlowBlox.UICore.Avalonia.Factory.PropertyView.Colorizer;

/// <summary>
/// Preserves registered-field highlighting in the native document renderer.
/// </summary>
public sealed class RegexColorizer(Regex regex, IBrush foreground) : DocumentColorizingTransformer
{
    protected override void ColorizeLine(DocumentLine line)
    {
        if (CurrentContext?.Document == null)
            return;
        var text = CurrentContext.Document.GetText(line);
        foreach (Match match in regex.Matches(text))
        {
            if (match.Success)
                ChangeLinePart(line.Offset + match.Index, line.Offset + match.Index + match.Length,
                    element => element.TextRunProperties.SetForegroundBrush(foreground));
        }
    }
}
