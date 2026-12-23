namespace FlowBlox.Core.Util.Knowledge.ContextSelection.Strategies;

internal sealed class SourceCoverageContextPassageSelectionStrategy : ContextPassageSelectionStrategy
{
    internal override IEnumerable<ContextPassage> Order(IReadOnlyList<ContextPassage> passages)
    {
        var ranked = OrderByRelevance(passages).ToArray();
        var bestPerSource = ranked.DistinctBy(passage => passage.SourceStart).ToArray();
        if (bestPerSource.Length < 2)
            return ranked;

        var firstPass = bestPerSource.ToHashSet();
        var adjacentWindows = new HashSet<(int SourceStart, int WindowIndex)>();
        foreach (var passage in bestPerSource)
        {
            adjacentWindows.Add((passage.SourceStart, passage.WindowIndex - 1));
            adjacentWindows.Add((passage.SourceStart, passage.WindowIndex + 1));
        }

        // Keep the relevance order within both the neighboring windows and the remaining windows.
        var remaining = ranked.Where(passage => !firstPass.Contains(passage))
            .OrderByDescending(passage => adjacentWindows.Contains((passage.SourceStart, passage.WindowIndex)));

        return bestPerSource.Concat(remaining);
    }
}
