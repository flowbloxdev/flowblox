using System.Text.RegularExpressions;

namespace FlowBlox.Core.Util.Knowledge;

internal static class KnowledgeEvidenceSelection
{
    internal static string Select(
        string text,
        int targetCharacters,
        IReadOnlyList<KnowledgeTextImportance> importance)
    {
        var lines = Regex.Matches(text, @"[^\r\n]+(?:\r?\n|$)");
        var passages = new List<ContextPassage>();
        foreach (Match line in lines)
        {
            var spans = importance
                .Where(span => span.Start < line.Index + line.Length && span.Start + span.Length > line.Index)
                .ToArray();
            passages.Add(new ContextPassage
            {
                Start = line.Index,
                Length = line.Length,
                Score = spans.Length > 0 ? spans.Average(span => span.Score) : 0
            });
        }

        return ContextPassageSelection.Select(text, targetCharacters, passages);
    }
}
