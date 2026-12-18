namespace FlowBlox.Core.Util.Knowledge;

internal abstract class ContextPassageSelectionStrategy
{
    internal abstract IEnumerable<ContextPassage> Order(IReadOnlyList<ContextPassage> passages);

    protected static IOrderedEnumerable<ContextPassage> OrderByRelevance(IEnumerable<ContextPassage> passages)
    {
        return passages.OrderByDescending(passage => passage.Score).ThenBy(passage => passage.Start);
    }
}
