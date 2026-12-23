using System.Text;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Util.Knowledge.ContextSelection.Strategies;

namespace FlowBlox.Core.Util.Knowledge.ContextSelection;

internal static class ContextPassageSelection
{
    internal static string Select(
        string context,
        int targetCharacters,
        IReadOnlyList<ContextPassage> passages,
        ContextSelectionStrategy strategy = ContextSelectionStrategy.SourceCoverage)
    {
        var selected = Pick(context.Length, targetCharacters, passages, strategy);
        var result = new StringBuilder();
        var end = -1;
        foreach (var passage in Ranges(selected).OrderBy(item => item.Start))
        {
            var start = Math.Max(end, passage.Start);
            var passageEnd = passage.Start + passage.Length;
            if (start >= passageEnd)
                continue;

            if (end >= 0 && start > end)
                result.AppendLine().AppendLine();

            result.Append(context, start, passageEnd - start);
            end = passageEnd;
        }

        return result.ToString().Trim();
    }

    private static IReadOnlyList<ContextPassage> Pick(
        int contextLength,
        int targetCharacters,
        IReadOnlyList<ContextPassage> passages,
        ContextSelectionStrategy strategy)
    {
        if (targetCharacters <= 0)
            throw new ArgumentOutOfRangeException(nameof(targetCharacters));

        var selected = new List<ContextPassage>();
        var selectionStrategy = ContextPassageSelectionStrategyFactory.Create(strategy);
        foreach (var passage in selectionStrategy.Order(passages))
        {
            if (CoveredLength(Ranges(selected)) >= targetCharacters)
                break;

            if (passage.Start < 0 || passage.Length <= 0 || passage.Start > contextLength - passage.Length)
                throw new InvalidDataException("Context passage is outside the original text.");

            selected.Add(passage);
            if (passage.HeaderLength < 0 || passage.HeaderStart < 0 || passage.HeaderStart > contextLength - passage.HeaderLength)
                throw new InvalidDataException("Source header is outside the original text.");
        }

        return selected;
    }

    private static IEnumerable<ContextPassage> Ranges(IEnumerable<ContextPassage> passages)
    {
        foreach (var passage in passages)
        {
            if (passage.HeaderLength > 0)
            {
                yield return new ContextPassage
                {
                    Start = passage.HeaderStart,
                    Length = passage.HeaderLength
                };
            }
            yield return passage;
        }
    }

    private static int CoveredLength(IEnumerable<ContextPassage> passages)
    {
        var length = 0;
        var end = 0;
        foreach (var passage in passages.OrderBy(item => item.Start))
        {
            var passageEnd = passage.Start + passage.Length;
            length += Math.Max(0, passageEnd - Math.Max(end, passage.Start));
            end = Math.Max(end, passageEnd);
        }
        return length;
    }
}
