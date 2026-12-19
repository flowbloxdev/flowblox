using System.Text;
using System.Text.RegularExpressions;

namespace FlowBlox.Core.Util.TextCompression;

internal static class LineTextDeduplicator
{
    internal const int DefaultMinimumMatchCharacters = 160;
    private static readonly Regex LineBreaks = new(@"\r\n|[\r\n\v\f\u0085\u2028\u2029]");
    private static readonly Regex HorizontalWhitespace = new(@"[^\S\r\n\v\f\u0085\u2028\u2029]+");
    private static readonly Regex SourceDelimiter = new(@"(?m)((?:\r?\n)?^--- SOURCE ---\r?\n)");

    internal static string Compress(
        string text,
        int minimumMatchCharacters,
        CancellationToken cancellationToken,
        TextCompressionOutputOptions? outputOptions = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minimumMatchCharacters);
        cancellationToken.ThrowIfCancellationRequested();

        var candidates = FindRepeatedPassages(text, minimumMatchCharacters, cancellationToken);
        var prefix = ReferencedTextFormat.FindUnusedPrefix(text);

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

        if (outputOptions != null && !outputOptions.CollapseWhitespace && !outputOptions.ReplaceLineBreaks)
            outputOptions = null;

        var normalizedText = outputOptions == null ? text : NormalizeOutputText(text, outputOptions);
        if (blocks.Count == 0)
            return ReferencedTextFormat.KeepOriginal(normalizedText);

        var content = new StringBuilder();
        var cursor = 0;
        foreach (var replacement in replacements.OrderBy(value => value.Start))
        {
            cancellationToken.ThrowIfCancellationRequested();
            AppendContent(cursor, replacement.Start - cursor);
            content.Append(replacement.Marker);
            cursor = replacement.Start + replacement.Length;
        }
        AppendContent(cursor, text.Length - cursor);

        // Normalize the payloads before writing reference lengths. Header and reference syntax retain their formatting.
        IReadOnlyList<string> payloads = outputOptions == null
            ? blocks
            : blocks.Select(block => NormalizeOutputText(block, outputOptions)).ToArray();
        var compressed = ReferencedTextFormat.Encode(content.ToString(), prefix, payloads);
        return compressed.Length < normalizedText.Length ? compressed : ReferencedTextFormat.KeepOriginal(normalizedText);

        void AppendContent(int start, int length)
        {
            if (outputOptions != null)
                content.Append(NormalizeOutputText(text.Substring(start, length), outputOptions));
            else
                content.Append(text, start, length);
        }
    }

    internal static IReadOnlyCollection<string> FindRepeatedPassages(
        string text,
        int minimumMatchCharacters,
        CancellationToken cancellationToken,
        bool includeIndividualLines = false)
    {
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

        if (includeIndividualLines)
        {
            // Long local matches can hide a line that also occurs in many unrelated sources.
            foreach (var (line, occurrences) in positions)
            {
                if (line.Length >= minimumMatchCharacters && occurrences.Count > 1)
                    candidates.Add(line);
            }
        }

        return candidates;
    }

    internal static IReadOnlyList<int> FindOccurrences(
        string text,
        string candidate,
        CancellationToken cancellationToken) =>
        FindOccurrences(text, candidate, [], cancellationToken);

    private static string NormalizeOutputText(string text, TextCompressionOutputOptions options)
    {
        if (!options.ReplaceLineBreaks)
            return options.CollapseWhitespace ? HorizontalWhitespace.Replace(text, " ") : text;

        // Keep source markers on their own lines when flattening the payload.
        var sections = SourceDelimiter.Split(text);
        for (var index = 0; index < sections.Length; index += 2)
        {
            var section = LineBreaks.Replace(sections[index], " ");
            sections[index] = options.CollapseWhitespace ? HorizontalWhitespace.Replace(section, " ") : section;
        }

        return string.Concat(sections);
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
