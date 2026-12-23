using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Util.Knowledge.ContextSelection;

namespace FlowBlox.Core.Models.Components.Knowledge.PassageReduction;

[FlowBloxSpecialExplanation("RepeatedPassageReducer_SpecialExplanation")]
[PluralDisplayName(nameof(FlowBloxTexts.RepeatedPassageReducer_DisplayName_Plural), typeof(FlowBloxTexts))]
[Display(Name = "RepeatedPassageReducer_DisplayName", Description = "RepeatedPassageReducer_Description", ResourceType = typeof(FlowBloxTexts))]
public sealed class RepeatedPassageReducer : RepeatedPassageReducerBase
{
    internal override bool AllowsOverlappingScores => true;

    [Range(0d, 1d)]
    [Display(Name = "RepeatedPassageReducer_MaximumRemovalScore", Description = "RepeatedPassageReducer_MaximumRemovalScore_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 3)]
    public double MaximumRemovalScore { get; set; } = 0.10;

    [Range(0d, 1d)]
    [Display(Name = "RepeatedPassageReducer_MaximumRemovedBudgetShare", Description = "RepeatedPassageReducer_MaximumRemovedBudgetShare_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 4)]
    public double MaximumRemovedBudgetShare { get; set; } = 0.25;

    private protected override int? GetRemovalBudget(int inputCharacters) =>
        (int)Math.Floor(this.Resolve(reducer => reducer.MaximumRemovedBudgetShare) * inputCharacters);

    private protected override bool CanRemove(
        string text,
        string passage,
        IReadOnlyList<(int Start, int SourceIndex)> occurrences,
        IReadOnlyList<ContextSourceRange> sources,
        PassageScoring scoring)
    {
        var maximumRemovalScore = this.Resolve(reducer => reducer.MaximumRemovalScore);
        if (!IsLowRelevance(scoring.Evaluate(passage), maximumRemovalScore))
            return false;

        var representatives = occurrences.DistinctBy(occurrence => occurrence.SourceIndex).ToArray();
        var sampleIndices = new[] { 0, representatives.Length / 2, representatives.Length - 1 };
        foreach (var index in sampleIndices.Distinct())
        {
            var occurrence = representatives[index];
            var source = sources[occurrence.SourceIndex];
            var start = Math.Max(source.Start, occurrence.Start - NeighborCharacters);
            var end = Math.Min(source.Start + source.Length, occurrence.Start + passage.Length + NeighborCharacters);
            if (!IsLowRelevance(scoring.Evaluate(text[start..end]), maximumRemovalScore))
                return false;
        }

        return true;
    }

    private static bool IsLowRelevance(double? score, double threshold) => score is double relevance && relevance < threshold;
}
