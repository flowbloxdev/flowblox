namespace FlowBlox.Core.Util.Knowledge.ContextSelection.Strategies;

internal abstract class ContextPassageSelectionStrategy
{
    internal abstract IEnumerable<ContextPassage> Order(IReadOnlyList<ContextPassage> passages);

    protected static IOrderedEnumerable<ContextPassage> OrderByRelevance(IEnumerable<ContextPassage> passages)
    {
        return passages.OrderByDescending(passage => passage.Score).ThenBy(passage => passage.Start);
    }
}
