using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Util.Knowledge.ContextSelection;

namespace FlowBlox.Core.Models.Components.Knowledge.PassageReduction;

[FlowBloxSpecialExplanation("ContextContributionPassageReducer_SpecialExplanation")]
[PluralDisplayName(nameof(FlowBloxTexts.ContextContributionPassageReducer_DisplayName_Plural), typeof(FlowBloxTexts))]
[Display(Name = "ContextContributionPassageReducer_DisplayName", Description = "ContextContributionPassageReducer_Description", ResourceType = typeof(FlowBloxTexts))]
public sealed class ContextContributionPassageReducer : RepeatedPassageReducerBase
{
    private protected override bool CanRemove(
        string text,
        string passage,
        IReadOnlyList<(int Start, int SourceIndex)> occurrences,
        IReadOnlyList<ContextSourceRange> sources,
        PassageScoring scoring)
    {
        // Every occurrence can give a shared passage a different meaning.
        return occurrences.All(occurrence => HasNoPositiveContribution(
            text,
            sources[occurrence.SourceIndex],
            occurrence.Start,
            passage.Length,
            scoring));
    }

    private static bool HasNoPositiveContribution(
        string text,
        ContextSourceRange source,
        int passageStart,
        int passageLength,
        PassageScoring scoring)
    {
        var passageEnd = passageStart + passageLength;
        var bodyStart = source.Start + source.HeaderLength;
        var sourceEnd = source.Start + source.Length;
        var start = Math.Max(bodyStart, passageStart - NeighborCharacters);
        var end = Math.Min(sourceEnd, passageEnd + NeighborCharacters);
        var withPassage = scoring.Evaluate(text[start..end]);

        // Use the same context on both sides of the comparison. If it does not fit, keep the passage.
        if (!withPassage.HasValue)
            return false;

        var withoutPassage = string.Concat(text.AsSpan(start, passageStart - start), text.AsSpan(passageEnd, end - passageEnd));
        return scoring.Evaluate(withoutPassage) is double baseline && withPassage.Value <= baseline;
    }
}
