using FlowBlox.Core.Enums;

namespace FlowBlox.Core.Util.Knowledge.ContextSelection.Strategies;

internal static class ContextPassageSelectionStrategyFactory
{
    internal static ContextPassageSelectionStrategy Create(ContextSelectionStrategy strategy)
    {
        return strategy switch
        {
            ContextSelectionStrategy.SourceCoverage => new SourceCoverageContextPassageSelectionStrategy(),
            ContextSelectionStrategy.HighestRelevance => new HighestRelevanceContextPassageSelectionStrategy(),
            ContextSelectionStrategy.SourceCoverageWithNeighbors => new NeighborAwareContextPassageSelectionStrategy(),
            _ => throw new ArgumentOutOfRangeException(nameof(strategy), strategy, null)
        };
    }
}
