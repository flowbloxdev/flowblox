using System.Text;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Util.LocalAI.Master;
using FlowBlox.Core.Util.TextCompression;

namespace FlowBlox.Core.Util.Knowledge;

internal static class RepeatedPassageFilter
{
    private const int NeighborCharacters = 120;

    internal static string Apply(
        string text,
        ContextSelectionOptions selection,
        Func<string, double?> score,
        OnnxInferenceContext inference)
    {
        var options = selection.RepeatedPassages!;
        if (string.IsNullOrEmpty(selection.SourceSeparator))
            return text;

        var sources = ContextSourceRanges.Split(text, selection.SourceSeparator, selection.SourceHeaderLines);
        var requiredSources = options.RequiredSourceCount(sources.Count);
        var remainingRemovalCharacters = options.RemovalBudget(selection.TargetCharacters);
        if (sources.Count < requiredSources || remainingRemovalCharacters == 0)
            return text;

        var minimumLength = options.MinimumPassageCharacters(selection.TargetCharacters, sources.Count);
        var token = inference.CancellationToken;
        var candidates = LineTextDeduplicator
            .FindRepeatedPassages(text, minimumLength, token, includeIndividualLines: true)
            .Select(passage => new RepeatedPassageCandidate
            {
                Text = passage,
                Occurrences = FindSourceOccurrences(text, passage, sources, token)
            })
            .Where(candidate => candidate.Occurrences.Select(occurrence => occurrence.SourceIndex).Distinct().Count() >= requiredSources)
            .OrderByDescending(candidate => candidate.SavedBudgetShare(selection.TargetCharacters))
            .ThenByDescending(candidate => candidate.Text.Length)
            .ThenBy(candidate => candidate.Text, StringComparer.Ordinal)
            .ToArray();

        var prefix = ReferencedTextFormat.FindUnusedPrefix(text);
        var blocks = new List<string>();
        var references = new List<(int Start, int Length, string Marker)>();
        var scored = 0;
        var removed = 0;
        var overBudget = 0;
        var overlapping = 0;

        foreach (var candidate in candidates)
        {
            token.ThrowIfCancellationRequested();
            var length = candidate.Text.Length;
            var available = candidate.Occurrences.Where(occurrence =>
                !references.Any(reference => occurrence.Start < reference.Start + reference.Length
                    && occurrence.Start + length > reference.Start)).ToArray();
            var representatives = available.DistinctBy(occurrence => occurrence.SourceIndex).ToArray();
            if (representatives.Length < requiredSources)
            {
                overlapping++;
                continue;
            }

            // A whole block is cleared at once. Skip it if clearing all its references exceeds the budget.
            var removalCharacters = (long)length * available.Length;
            if (removalCharacters > remainingRemovalCharacters)
            {
                overBudget++;
                continue;
            }

            var canRemove = IsLowRelevance(candidate.Text);
            if (canRemove)
            {
                // A shared definition or table fragment can matter because of its neighboring text.
                // Sample distinct original sources before removing all occurrences of the block.
                var sampleIndices = new[] { 0, representatives.Length / 2, representatives.Length - 1 };
                canRemove = sampleIndices.Distinct().All(index =>
                {
                    var occurrence = representatives[index];
                    var source = sources[occurrence.SourceIndex];
                    var start = Math.Max(source.Start, occurrence.Start - NeighborCharacters);
                    var end = Math.Min(source.Start + source.Length, occurrence.Start + length + NeighborCharacters);
                    return IsLowRelevance(text[start..end]);
                });
            }

            // A retained passage must leave its spans available for smaller candidates with their own relevance checks.
            if (!canRemove)
                continue;

            blocks.Add(string.Empty);
            removed++;
            remainingRemovalCharacters -= (int)removalCharacters;
            var marker = ReferencedTextFormat.Marker(prefix, blocks.Count);
            foreach (var occurrence in available)
                references.Add((occurrence.Start, length, marker));
        }

        // Expand the references before scoring context windows. Empty blocks remove only their own spans.
        var filtered = text;
        if (removed > 0)
        {
            var body = new StringBuilder();
            var cursor = 0;
            foreach (var reference in references.OrderBy(reference => reference.Start))
            {
                body.Append(text, cursor, reference.Start - cursor);
                body.Append(reference.Marker);
                cursor = reference.Start + reference.Length;
            }
            body.Append(text, cursor, text.Length - cursor);
            filtered = ReferencedTextFormat.Decompress(ReferencedTextFormat.Encode(body.ToString(), prefix, blocks), token);
        }

        inference.Report($"ONNX repeated passage filtering: {removed}/{candidates.Length} passages removed, "
            + $"{text.Length - filtered.Length} characters saved across {sources.Count} sources, "
            + $"{scored} relevance checks.");

        if (TraceSettings.OnnxContextSelectionEnabled)
        {
            inference.Report($"ONNX repeated passage filtering diagnostics: {overBudget} candidates over the remaining removal budget, "
                + $"{overlapping} below the source threshold after excluding overlaps.");
        }

        return filtered;

        bool IsLowRelevance(string passage)
        {
            scored++;
            return score(passage) is double relevance && relevance < options.MaximumRemovalScore;
        }
    }

    private static List<(int Start, int SourceIndex)> FindSourceOccurrences(
        string text,
        string passage,
        IReadOnlyList<ContextSourceRange> sources,
        CancellationToken token)
    {
        var valid = new List<(int Start, int SourceIndex)>();
        var sourceIndex = 0;
        foreach (var start in LineTextDeduplicator.FindOccurrences(text, passage, token))
        {
            while (sourceIndex + 1 < sources.Count && start >= sources[sourceIndex + 1].Start)
                sourceIndex++;

            // A reference must fit completely in a source body. Separators and headers remain literal.
            var source = sources[sourceIndex];
            if (start >= source.Start + source.HeaderLength && start + passage.Length <= source.Start + source.Length)
                valid.Add((start, sourceIndex));
        }
        return valid;
    }
}
