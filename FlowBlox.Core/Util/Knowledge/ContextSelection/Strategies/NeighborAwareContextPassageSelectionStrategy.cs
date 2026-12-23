namespace FlowBlox.Core.Util.Knowledge.ContextSelection.Strategies;

internal sealed class NeighborAwareContextPassageSelectionStrategy : ContextPassageSelectionStrategy
{
    private const double NeighborScoreWeight = 0.6;

    internal override IEnumerable<ContextPassage> Order(IReadOnlyList<ContextPassage> passages)
    {
        var coverageOrder = new SourceCoverageContextPassageSelectionStrategy().Order(passages).ToArray();
        var windows = passages.ToLookup(passage => (passage.SourceStart, passage.WindowIndex));
        var emitted = new HashSet<ContextPassage>();
        var neighbors = new PriorityQueue<ContextPassage, (double NegativeScore, int Start)>();

        foreach (var hit in coverageOrder.DistinctBy(passage => passage.SourceStart))
        {
            // A direct neighbor can complete a strong hit. Discount it so new sources still have priority at similar scores.
            while (neighbors.TryPeek(out var neighbor, out var priority) && -priority.NegativeScore > hit.Score)
            {
                neighbors.Dequeue();
                if (emitted.Add(neighbor))
                    yield return neighbor;
            }

            emitted.Add(hit);
            yield return hit;

            var adjacent = windows[(hit.SourceStart, hit.WindowIndex - 1)]
                .Concat(windows[(hit.SourceStart, hit.WindowIndex + 1)]);
            foreach (var passage in adjacent)
                neighbors.Enqueue(passage, (-passage.Score * NeighborScoreWeight, passage.Start));
        }

        foreach (var passage in coverageOrder)
        {
            if (emitted.Add(passage))
                yield return passage;
        }
    }
}
