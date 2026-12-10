using System.Text.RegularExpressions;

namespace FlowBlox.Core.Util.Knowledge;

internal static class KnowledgeEvidenceSelection
{
    internal static string Select(
        string text,
        string question,
        int targetCharacters,
        IReadOnlyList<KnowledgeTextImportance> importance)
    {
        var lines = Regex.Matches(text, @"[^\r\n]+(?:\r?\n|$)").Cast<Match>().ToArray();
        var questionWords = KnowledgeStructuredEvidence.Words(question);
        var scores = new double[lines.Length];
        var keep = new HashSet<int>();
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            var spans = importance.Where(span => span.Start < line.Index + line.Length && span.Start + span.Length > line.Index).ToArray();
            scores[index] = spans.Length > 0 ? spans.Average(span => span.Score) : 0;
            scores[index] += 0.3 * KnowledgeStructuredEvidence.Words(line.Value).Count(questionWords.Contains);
            if (Regex.IsMatch(line.Value, @"^\[\d+\]|^Source:|^\s*<|^\s*(?:xmlns|targetNamespace)\b|^\s*[A-Z][A-Z_\d]{1,}\s|^\s*\d{1,4}\s+\p{L}|\b(?:ByVal|Function)\b"))
            {
                // Keep whole technical rows and their wrapped continuations; never prune identifiers token by token.
                for (var adjacent = Math.Max(0, index - 2); adjacent <= Math.Min(lines.Length - 1, index + 2); adjacent++)
                    keep.Add(adjacent);
            }
        }

        var length = keep.Sum(index => lines[index].Length);
        foreach (var index in Enumerable.Range(0, lines.Length).OrderByDescending(index => scores[index]).ThenBy(index => index))
        {
            if (length >= targetCharacters)
                break;
            if (keep.Add(index))
                length += lines[index].Length;
        }

        return string.Concat(keep.Order().Select(index => lines[index].Value)).Trim();
    }
}
