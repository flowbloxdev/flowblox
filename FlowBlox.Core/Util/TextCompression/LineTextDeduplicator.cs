using System.Text;

namespace FlowBlox.Core.Util.TextCompression;

internal static class LineTextDeduplicator
{
    internal static string Compress(string text, int minimumMatchCharacters, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minimumMatchCharacters);
        cancellationToken.ThrowIfCancellationRequested();

        var lines = SplitLines(text);
        var positions = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        var candidates = new HashSet<string>(StringComparer.Ordinal);
        var index = 0;
        while (index < lines.Count)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var matchLines = FindMatch(text, lines, index, positions, cancellationToken);
            var end = index + Math.Max(1, matchLines);
            var matchLength = lines[end - 1].Start + lines[end - 1].Length - lines[index].Start;
            if (matchLines > 0 && matchLength >= minimumMatchCharacters)
                candidates.Add(text.Substring(lines[index].Start, matchLength));
            else
                end = index + 1;

            for (; index < end; index++)
            {
                var line = lines[index];
                var value = text.Substring(line.Start, line.Length);
                if (string.IsNullOrWhiteSpace(value))
                    continue;

                if (!positions.TryGetValue(value, out var previous))
                {
                    previous = new List<int>();
                    positions.Add(value, previous);
                }
                previous.Add(index);
            }
        }

        var prefix = "[[ref:";
        while (text.Contains(prefix, StringComparison.Ordinal))
            prefix += "_";

        var blocks = new List<string>();
        var replacements = new List<(int Start, int Length, string Marker)>();
        foreach (var candidate in candidates.OrderByDescending(value => value.Length).ThenBy(value => value, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var occurrences = FindOccurrences(text, candidate, replacements, cancellationToken);
            var marker = ReferencedTextFormat.Marker(prefix, blocks.Count + 1);
            var saving = (long)occurrences.Count * (candidate.Length - marker.Length) - candidate.Length - 40;
            if (occurrences.Count < 2 || saving <= 0)
                continue;

            blocks.Add(candidate);
            foreach (var occurrence in occurrences)
                replacements.Add((occurrence, candidate.Length, marker));
        }

        if (blocks.Count == 0)
            return ReferencedTextFormat.KeepOriginal(text);

        var content = new StringBuilder();
        var cursor = 0;
        foreach (var replacement in replacements.OrderBy(value => value.Start))
        {
            cancellationToken.ThrowIfCancellationRequested();
            content.Append(text, cursor, replacement.Start - cursor);
            content.Append(replacement.Marker);
            cursor = replacement.Start + replacement.Length;
        }
        content.Append(text, cursor, text.Length - cursor);

        var compressed = ReferencedTextFormat.Encode(content.ToString(), prefix, blocks);
        return compressed.Length < text.Length ? compressed : ReferencedTextFormat.KeepOriginal(text);
    }

    private static List<(int Start, int Length)> SplitLines(string text)
    {
        var lines = new List<(int Start, int Length)>();
        var start = 0;
        for (var cursor = 0; cursor < text.Length; cursor++)
        {
            if (text[cursor] != '\r' && text[cursor] != '\n')
                continue;

            if (text[cursor] == '\r' && cursor + 1 < text.Length && text[cursor + 1] == '\n')
                cursor++;

            lines.Add((start, cursor - start + 1));
            start = cursor + 1;
        }
        if (start < text.Length)
            lines.Add((start, text.Length - start));

        return lines;
    }

    private static int FindMatch(
        string text,
        IReadOnlyList<(int Start, int Length)> lines,
        int index,
        Dictionary<string, List<int>> positions,
        CancellationToken cancellationToken)
    {
        var first = lines[index];
        if (!positions.TryGetValue(text.Substring(first.Start, first.Length), out var previous))
            return 0;

        var longest = 0;
        foreach (var candidate in previous)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var length = 0;
            while (index + length < lines.Count && candidate + length < index)
            {
                if ((length & 255) == 0)
                    cancellationToken.ThrowIfCancellationRequested();

                var left = lines[candidate + length];
                var right = lines[index + length];
                if (!text.AsSpan(left.Start, left.Length).SequenceEqual(text.AsSpan(right.Start, right.Length)))
                    break;

                length++;
            }

            longest = Math.Max(longest, length);
            if (index + longest == lines.Count)
                break;
        }
        return longest;
    }

    private static List<int> FindOccurrences(
        string text,
        string candidate,
        List<(int Start, int Length, string Marker)> replacements,
        CancellationToken cancellationToken)
    {
        var result = new List<int>();
        var cursor = 0;
        while (cursor <= text.Length - candidate.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var start = text.IndexOf(candidate, cursor, StringComparison.Ordinal);
            if (start < 0)
                break;

            var end = start + candidate.Length;
            var startsLine = start == 0 || text[start - 1] == '\n' || (text[start - 1] == '\r' && text[start] != '\n');
            var endsLine = end == text.Length || text[end - 1] == '\n' || (text[end - 1] == '\r' && text[end] != '\n');
            var overlaps = replacements.Any(value => start < value.Start + value.Length && end > value.Start);
            if (startsLine && endsLine && !overlaps)
            {
                result.Add(start);
                cursor = end;
            }
            else
            {
                cursor = start + 1;
            }
        }
        return result;
    }
}
