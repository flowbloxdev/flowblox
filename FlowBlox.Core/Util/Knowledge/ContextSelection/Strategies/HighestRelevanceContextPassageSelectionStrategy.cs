namespace FlowBlox.Core.Util.Knowledge.ContextSelection.Strategies;

internal sealed class HighestRelevanceContextPassageSelectionStrategy : ContextPassageSelectionStrategy
{
    internal override IEnumerable<ContextPassage> Order(IReadOnlyList<ContextPassage> passages)
    {
        return OrderByRelevance(passages);
    }
}
