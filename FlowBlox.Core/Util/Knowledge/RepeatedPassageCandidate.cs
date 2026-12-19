namespace FlowBlox.Core.Util.Knowledge;

internal sealed class RepeatedPassageCandidate
{
    public required string Text { get; init; }
    public required List<(int Start, int SourceIndex)> Occurrences { get; init; }

    public double SavedBudgetShare(int targetCharacters) =>
        (double)Text.Length * Occurrences.Count / targetCharacters;
}
