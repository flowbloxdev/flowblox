using System.Text.RegularExpressions;

namespace FlowBlox.Core.Util.Knowledge.ContextSelection;

internal static class ContextSourceRanges
{
    internal static IReadOnlyList<ContextSourceRange> Split(string context, string? separator, int headerLines)
    {
        var result = new List<ContextSourceRange>();
        // Match either line ending in a configured separator while keeping offsets in the original text.
        var lineEndingSeparator = separator?.Contains('\n') == true
            ? new Regex(string.Join(@"\r?\n", separator.Replace("\r\n", "\n").Split('\n').Select(Regex.Escape)))
            : null;
        var start = 0;
        while (start < context.Length)
        {
            var next = -1;
            var separatorLength = 0;
            if (lineEndingSeparator != null)
            {
                var match = lineEndingSeparator.Match(context, start);
                if (match.Success)
                {
                    next = match.Index;
                    separatorLength = match.Length;
                }
            }
            else if (!string.IsNullOrEmpty(separator))
            {
                next = context.IndexOf(separator, start, StringComparison.Ordinal);
                separatorLength = separator.Length;
            }
            var end = next < 0 ? context.Length : next;
            if (end > start && !string.IsNullOrWhiteSpace(context[start..end]))
            {
                result.Add(new ContextSourceRange
                {
                    Start = start,
                    Length = end - start,
                    HeaderLength = HeaderLength(context, start, end, headerLines)
                });
            }
            if (next < 0)
                break;

            start = next + separatorLength;
        }
        return result;
    }

    private static int HeaderLength(string text, int start, int end, int lines)
    {
        var cursor = start;
        for (var line = 0; line < lines && cursor < end; line++)
        {
            while (cursor < end && text[cursor] != '\r' && text[cursor] != '\n')
                cursor++;

            if (cursor < end && text[cursor++] == '\r' && cursor < end && text[cursor] == '\n')
                cursor++;
        }
        return cursor - start;
    }
}
