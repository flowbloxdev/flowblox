using System.Text;
using System.Text.RegularExpressions;

namespace FlowBlox.Core.Util.TextCompression;

internal static class LineTextDeduplicator
{
    internal const int DefaultMinimumMatchCharacters = 160;
    internal const int DefaultMaximumMatchLineLength = 250;
    private static readonly Regex LineBreaks = new(@"\r\n|[\r\n\v\f\u0085\u2028\u2029]");
    private static readonly Regex HorizontalWhitespace = new(@"[^\S\r\n\v\f\u0085\u2028\u2029]+");
    private static readonly Regex SourceDelimiter = new(@"(?m)((?:\r?\n)?^--- SOURCE ---\r?\n)");

    internal static string Compress(
        string text,
        int minimumMatchCharacters,
        CancellationToken cancellationToken,
        TextCompressionOutputOptions? outputOptions = null,
        int maximumMatchLineLength = DefaultMaximumMatchLineLength)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minimumMatchCharacters);
        cancellationToken.ThrowIfCancellationRequested();

        var wordBoundaries = FindMatchLineBreaks(text, maximumMatchLineLength, cancellationToken);
        var candidates = FindRepeatedPassages(text, minimumMatchCharacters, cancellationToken, wordBoundaries: wordBoundaries);
        var prefix = ReferencedTextFormat.FindUnusedPrefix(text);

        var blocks = new List<string>();
        var occurrenceCounts = new List<int>();
        var replacements = new List<(int Start, int Length, int BlockIndex)>();
        foreach (var candidate in candidates.OrderByDescending(value => value.Length).ThenBy(value => value, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var occurrences = FindOccurrences(text, candidate, replacements, cancellationToken, wordBoundaries);
            var marker = ReferencedTextFormat.Marker(prefix, blocks.Count + 1);
            var saving = (long)occurrences.Count * (candidate.Length - marker.Length) - candidate.Length - 40;
            if (occurrences.Count < 2 || saving <= 0)
                continue;

            var blockIndex = blocks.Count;
            blocks.Add(candidate);
            occurrenceCounts.Add(occurrences.Count);
            foreach (var occurrence in occurrences)
                replacements.Add((occurrence, candidate.Length, blockIndex));
        }

        if (outputOptions != null && !outputOptions.CollapseWhitespace && !outputOptions.ReplaceLineBreaks)
            outputOptions = null;

        var normalizedText = outputOptions == null ? text : NormalizeOutputText(text, outputOptions);
        if (blocks.Count == 0)
            return ReferencedTextFormat.KeepOriginal(normalizedText);

        // Compare the actual payloads after normalization. Variants can now share a prefix or become identical.
        var payloads = outputOptions == null
            ? blocks.ToArray()
            : blocks.Select(block => NormalizeOutputText(block, outputOptions)).ToArray();
        var (compactedPayloads, referenceText) = CompactPayloads(payloads, occurrenceCounts, prefix, cancellationToken);

        var content = new StringBuilder();
        var cursor = 0;
        foreach (var replacement in replacements.OrderBy(value => value.Start))
        {
            cancellationToken.ThrowIfCancellationRequested();
            AppendContent(cursor, replacement.Start - cursor);
            content.Append(referenceText[replacement.BlockIndex]);
            cursor = replacement.Start + replacement.Length;
        }
        AppendContent(cursor, text.Length - cursor);

        var compressed = ReferencedTextFormat.Encode(content.ToString(), prefix, compactedPayloads);
        return compressed.Length < normalizedText.Length ? compressed : ReferencedTextFormat.KeepOriginal(normalizedText);

        void AppendContent(int start, int length)
        {
            if (outputOptions != null)
                content.Append(NormalizeOutputText(text.Substring(start, length), outputOptions));
            else
                content.Append(text, start, length);
        }
    }

    private static (IReadOnlyList<string> Payloads, string[] References) CompactPayloads(
        string[] payloads,
        IReadOnlyList<int> occurrenceCounts,
        string prefix,
        CancellationToken cancellationToken)
    {
        var compacted = new List<string>();
        var references = new string[payloads.Length];
        var shortestFirst = Enumerable.Range(0, payloads.Length).OrderBy(index => payloads[index].Length);
        foreach (var index in shortestFirst)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var payload = payloads[index];
            var sharedIndex = -1;
            // The kept payloads are ordered by length, so the first match here leaves the shortest suffix.
            for (var candidate = compacted.Count - 1; candidate >= 0; candidate--)
            {
                var existing = compacted[candidate];
                var suffixLength = payload.Length - existing.Length;
                if ((long)suffixLength * occurrenceCounts[index] >= payload.Length)
                    break;

                if (payload.StartsWith(existing, StringComparison.Ordinal))
                {
                    sharedIndex = candidate;
                    break;
                }
            }

            if (sharedIndex < 0)
            {
                compacted.Add(payload);
                references[index] = ReferencedTextFormat.Marker(prefix, compacted.Count);
                continue;
            }

            // Keep the suffix at the occurrence so the format can still use flat references.
            var suffix = payload[compacted[sharedIndex].Length..];
            references[index] = ReferencedTextFormat.Marker(prefix, sharedIndex + 1) + suffix;
        }

        if (compacted.Count == payloads.Length)
        {
            // Preserve the existing reference numbering when no payloads can be merged.
            for (var index = 0; index < payloads.Length; index++)
                references[index] = ReferencedTextFormat.Marker(prefix, index + 1);
            return (payloads, references);
        }

        return (compacted, references);
    }

    internal static IReadOnlyCollection<string> FindRepeatedPassages(
        string text,
        int minimumMatchCharacters,
        CancellationToken cancellationToken,
        bool includeIndividualLines = false,
        IReadOnlySet<int>? wordBoundaries = null)
    {
        var candidates = new HashSet<string>(StringComparer.Ordinal);
        AddRepeatedPassages(text, minimumMatchCharacters, cancellationToken, includeIndividualLines, SplitLines(text), candidates);
        if (wordBoundaries is { Count: > 0 })
            AddRepeatedPassages(text, minimumMatchCharacters, cancellationToken, includeIndividualLines, SplitLines(text, wordBoundaries), candidates);

        return candidates;
    }

    private static void AddRepeatedPassages(
        string text,
        int minimumMatchCharacters,
        CancellationToken cancellationToken,
        bool includeIndividualLines,
        List<(int Start, int Length)> lines,
        HashSet<string> candidates)
    {
        var positions = new Dictionary<string, List<int>>(StringComparer.Ordinal);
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
    }

    internal static IReadOnlyList<int> FindOccurrences(
        string text,
        string candidate,
        CancellationToken cancellationToken,
        IReadOnlySet<int>? wordBoundaries = null) =>
        FindOccurrences(text, candidate, [], cancellationToken, wordBoundaries);

    internal static IReadOnlySet<int>? FindMatchLineBreaks(
        string text,
        int maximumMatchLineLength,
        CancellationToken cancellationToken,
        IEnumerable<(int Start, int Length)>? sourceBodies = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximumMatchLineLength);
        if (maximumMatchLineLength == 0 || text.Length <= maximumMatchLineLength)
            return null;

        HashSet<int>? boundaries = null;
        foreach (var (bodyStart, length) in sourceBodies ?? [(0, text.Length)])
        {
            cancellationToken.ThrowIfCancellationRequested();
            var body = text.AsSpan(bodyStart, length);
            var line = body.Trim();
            if (line.Length <= maximumMatchLineLength || line.IndexOfAny('\r', '\n') >= 0)
                continue;

            // Treat spaces as line boundaries only while matching. All offsets still refer to the original text.
            var start = bodyStart + length - body.TrimStart().Length;
            var end = start + line.Length;
            while (end - start > maximumMatchLineLength)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var separator = text.LastIndexOf(' ', start + maximumMatchLineLength - 1, maximumMatchLineLength);
                if (separator <= start)
                {
                    // A long word or URL stays intact. Try the next space on the same line.
                    separator = text.IndexOf(' ', start + maximumMatchLineLength, end - start - maximumMatchLineLength);
                }

                if (separator < 0)
                    break;

                (boundaries ??= []).Add(separator);
                start = separator + 1;
            }
        }

        return boundaries;
    }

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

    private static List<(int Start, int Length)> SplitLines(string text, IReadOnlySet<int>? wordBoundaries = null)
    {
        var lines = new List<(int Start, int Length)>();
        var start = 0;
        for (var cursor = 0; cursor < text.Length; cursor++)
        {
            if (text[cursor] != '\r' && text[cursor] != '\n' && wordBoundaries?.Contains(cursor) != true)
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
        List<(int Start, int Length, int BlockIndex)> replacements,
        CancellationToken cancellationToken,
        IReadOnlySet<int>? wordBoundaries)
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
            var startsLine = start == 0 || IsLineBoundary(text, start, wordBoundaries);
            var endsLine = end == text.Length || IsLineBoundary(text, end, wordBoundaries);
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

    private static bool IsLineBoundary(string text, int offset, IReadOnlySet<int>? wordBoundaries)
    {
        var previous = text[offset - 1];
        return previous == '\n' ||
            (previous == '\r' && text[offset] != '\n') ||
            wordBoundaries?.Contains(offset - 1) == true;
    }
}
