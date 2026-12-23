using System.ComponentModel.DataAnnotations;
using System.Text;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Util.Knowledge.ContextSelection;
using FlowBlox.Core.Util.Resources;
using FlowBlox.Core.Util.TextCompression;
using SkiaSharp;

namespace FlowBlox.Core.Models.Components.Knowledge.PassageReduction;

[PluralDisplayName(nameof(FlowBloxTexts.RepeatedPassageReducerBase_DisplayName_Plural), typeof(FlowBloxTexts))]
public abstract class RepeatedPassageReducerBase : PassageReducer
{
    private protected const int NeighborCharacters = 120;

    [Range(2, int.MaxValue)]
    [Display(Name = "RepeatedPassageReducer_MinimumSourceCount", Description = "RepeatedPassageReducer_MinimumSourceCount_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 0)]
    public int MinimumRepeatedSourceCount { get; set; } = 5;

    [Range(0d, 1d)]
    [Display(Name = "RepeatedPassageReducer_MinimumSourceShare", Description = "RepeatedPassageReducer_MinimumSourceShare_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 1)]
    public double MinimumRepeatedSourceShare { get; set; } = 0.05;

    [Range(0d, 1d)]
    [Display(Name = "RepeatedPassageReducer_MinimumPassageBudgetShare", Description = "RepeatedPassageReducer_MinimumPassageBudgetShare_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 2)]
    public double MinimumPassageBudgetShare { get; set; } = 0.50;

    [Range(0, int.MaxValue)]
    [Display(Name = "TextMatching_MaximumMatchLineLength", Description = "TextMatching_MaximumMatchLineLength_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 5)]
    public int MaximumMatchLineLength { get; set; } = LineTextDeduplicator.DefaultMaximumMatchLineLength;

    public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.text_box_minus_outline, 16, SKColors.Teal);
    public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.text_box_minus_outline, 32, SKColors.Teal);

    private protected virtual int? GetRemovalBudget(int inputCharacters) => null;

    private protected abstract bool CanRemove(
        string text,
        string passage,
        IReadOnlyList<(int Start, int SourceIndex)> occurrences,
        IReadOnlyList<ContextSourceRange> sources,
        PassageScoring scoring);

    public override string Reduce(ContextSelectionConfiguration configuration, BaseRuntime runtime)
    {
        var token = runtime.GetCancellationToken();
        var text = configuration.Text;
        token.ThrowIfCancellationRequested();
        if (string.IsNullOrEmpty(configuration.SourceSeparator))
            return text;

        var sources = ContextSourceRanges.Split(text, configuration.SourceSeparator, configuration.SourceHeaderLines);
        var minimumSourceCount = this.Resolve(reducer => reducer.MinimumRepeatedSourceCount);
        var minimumSourceShare = this.Resolve(reducer => reducer.MinimumRepeatedSourceShare);
        var requiredSources = Math.Max(minimumSourceCount, (int)Math.Ceiling(minimumSourceShare * sources.Count));
        long? remainingRemovalCharacters = GetRemovalBudget(text.Length);
        if (sources.Count < requiredSources || remainingRemovalCharacters == 0)
            return text;

        // Scale the candidate length to the average budget per source.
        var minimumPassageShare = this.Resolve(reducer => reducer.MinimumPassageBudgetShare);
        var minimumLength = Math.Max(1, (int)Math.Ceiling(minimumPassageShare * configuration.TargetCharacters / sources.Count));
        var maximumMatchLineLength = this.Resolve(reducer => reducer.MaximumMatchLineLength);
        var sourceBodies = sources.Select(source => (
            Start: source.Start + source.HeaderLength,
            Length: source.Length - source.HeaderLength));
        var wordBoundaries = LineTextDeduplicator.FindMatchLineBreaks(text, maximumMatchLineLength, token, sourceBodies);
        var candidates = LineTextDeduplicator
            .FindRepeatedPassages(text, minimumLength, token, includeIndividualLines: true, wordBoundaries: wordBoundaries)
            .Select(passage => new RepeatedPassageCandidate
            {
                Text = passage,
                Occurrences = FindSourceOccurrences(text, passage, sources, token, wordBoundaries)
            })
            .Where(candidate => candidate.Occurrences.Select(occurrence => occurrence.SourceIndex).Distinct().Count() >= requiredSources)
            .OrderByDescending(candidate => candidate.SavedBudgetShare(configuration.TargetCharacters))
            .ThenByDescending(candidate => candidate.Text.Length)
            .ThenBy(candidate => candidate.Text, StringComparer.Ordinal)
            .ToArray();

        var prefix = ReferencedTextFormat.FindUnusedPrefix(text);
        var blocks = new List<string>();
        var references = new List<(int Start, int Length, string Marker)>();
        var scoring = new PassageScoring(configuration);
        var removed = 0;
        var overBudget = 0;
        var overlapping = 0;

        foreach (var candidate in candidates)
        {
            token.ThrowIfCancellationRequested();
            var length = candidate.Text.Length;
            var available = candidate.Occurrences
                .Where(occurrence => !references.Any(reference =>
                    occurrence.Start < reference.Start + reference.Length &&
                    occurrence.Start + length > reference.Start))
                .ToArray();
            if (available.Select(occurrence => occurrence.SourceIndex).Distinct().Count() < requiredSources)
            {
                overlapping++;
                continue;
            }

            // A whole block is cleared at once. Skip it if clearing all its references exceeds the budget.
            var removalCharacters = (long)length * available.Length;
            if (remainingRemovalCharacters is long budget && removalCharacters > budget)
            {
                overBudget++;
                continue;
            }

            // A retained passage must leave its spans available for smaller candidates with their own relevance checks.
            if (!CanRemove(text, candidate.Text, available, sources, scoring))
                continue;

            blocks.Add(string.Empty);
            removed++;
            remainingRemovalCharacters -= removalCharacters;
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

        runtime.Report($"Repeated passage filtering: {removed}/{candidates.Length} passages removed, "
            + $"{text.Length - filtered.Length} characters saved across {sources.Count} sources, "
            + $"{scoring.RequestCount} relevance checks.");

        if (TraceSettings.OnnxContextSelectionEnabled)
        {
            runtime.Report($"Repeated passage filtering diagnostics: {overBudget} candidates over the remaining removal budget, "
                + $"{overlapping} below the source threshold after excluding overlaps.");
        }

        return filtered;
    }

    private static List<(int Start, int SourceIndex)> FindSourceOccurrences(
        string text,
        string passage,
        IReadOnlyList<ContextSourceRange> sources,
        CancellationToken token,
        IReadOnlySet<int>? wordBoundaries)
    {
        var valid = new List<(int Start, int SourceIndex)>();
        var sourceIndex = 0;
        foreach (var start in LineTextDeduplicator.FindOccurrences(text, passage, token, wordBoundaries))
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
