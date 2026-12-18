using FlowBlox.Core.Enums;

namespace FlowBlox.Core.Util.Knowledge;

internal static class ContextPassageSelectionStrategyFactory
{
    internal static ContextPassageSelectionStrategy Create(ContextSelectionStrategy strategy)
    {
        return strategy switch
        {
            ContextSelectionStrategy.SourceCoverage => new SourceCoverageContextPassageSelectionStrategy(),
            ContextSelectionStrategy.HighestRelevance => new HighestRelevanceContextPassageSelectionStrategy(),
            _ => throw new ArgumentOutOfRangeException(nameof(strategy), strategy, null)
        };
    }
}
