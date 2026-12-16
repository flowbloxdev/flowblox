namespace FlowBlox.Core.Util.Knowledge;

internal static class ContextSourceRanges
{
    internal static IReadOnlyList<ContextSourceRange> Split(string context, string? separator, int headerLines)
    {
        var result = new List<ContextSourceRange>();
        var start = 0;
        while (start < context.Length)
        {
            var next = string.IsNullOrEmpty(separator)
                ? -1
                : context.IndexOf(separator, start, StringComparison.Ordinal);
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

            start = next + separator!.Length;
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
