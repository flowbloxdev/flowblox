using System.Text.RegularExpressions;

namespace FlowBlox.Core.Util.Knowledge;

internal static class KnowledgeStructuredEvidence
{
    private const string AttributePattern = "(?<key>[\\w:.-]+)\\s*=\\s*(?:\"(?<value>[^\"]*)\"|'(?<value>[^']*)')";
    private const string TagContent = "(?:[^\"'<>]|\"[^\"]*\"|'[^']*')*";

    internal static string? Select(string text, string question)
    {
        var terms = Words(question);
        var namedTag = new Regex("<(?<tag>(?:[\\w.-]+:)?(?:element|operation))\\b" + TagContent + ">", RegexOptions.CultureInvariant);
        var selected = new List<string>();
        foreach (Match match in namedTag.Matches(text))
        {
            var attributes = Attributes(match.Value);
            if (!attributes.TryGetValue("name", out var name) || !IsRequestedName(name, terms))
                continue;

            var block = ReadBlock(text, match, match.Groups["tag"].Value);
            if (block == null)
                continue;

            selected.Add(SummarizeSequence(block, name) ?? block);
        }

        if (selected.Count > 0)
        {
            var namespaces = Regex.Matches(text, AttributePattern)
                .Cast<Match>()
                .Where(match => match.Groups["key"].Value.StartsWith("xmlns", StringComparison.Ordinal)
                    || match.Groups["key"].Value == "targetNamespace")
                .Select(match => match.Value)
                .Distinct(StringComparer.Ordinal);
            var addresses = Regex.Matches(text, "<(?:[\\w.-]+:)?address\\b" + TagContent + "/>")
                .Cast<Match>()
                .Select(match => match.Value);
            return Citation(text) + string.Join("\n", namespaces.Concat(selected).Concat(addresses));
        }

        var headings = Regex.Matches(text, @"(?m)^[ \t]*\d+(?:\.\d+)+\.?[ \t]+(?<name>[\p{L}_][\p{L}\p{N}_]*)[^\r\n]*");
        for (var index = 0; index < headings.Count; index++)
        {
            var heading = headings[index];
            if (!IsRequestedName(heading.Groups["name"].Value, terms) || heading.Value.Contains("...", StringComparison.Ordinal))
                continue;

            var end = index + 1 < headings.Count ? headings[index + 1].Index : text.Length;
            return Citation(text) + text[heading.Index..end].Trim();
        }

        return null;
    }

    internal static HashSet<string> Words(string text)
    {
        var separated = Regex.Replace(text, @"(\p{Ll})(\p{Lu})", "$1 $2");
        separated = Regex.Replace(separated, @"(\p{Lu})(\p{Lu}\p{Ll})", "$1 $2");
        return Regex.Matches(separated, @"[\p{L}\p{N}_]{3,}")
            .Cast<Match>()
            .Select(match => match.Value.ToLowerInvariant())
            .ToHashSet(StringComparer.Ordinal);
    }

    private static bool IsRequestedName(string name, HashSet<string> question)
    {
        if (name.EndsWith("Response", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith("Result", StringComparison.OrdinalIgnoreCase))
            return false;

        return Words(name).Any(term => question.Contains(term)
            && term is not ("insert" or "create" or "update" or "delete" or "get" or "xml" or "soap" or "request"));
    }

    private static string? ReadBlock(string text, Match start, string tag)
    {
        if (start.Value.EndsWith("/>", StringComparison.Ordinal))
            return null;

        var tags = new Regex("</?" + Regex.Escape(tag) + "\\b" + TagContent + ">");
        var depth = 0;
        foreach (Match match in tags.Matches(text, start.Index))
        {
            if (match.Value.StartsWith("</", StringComparison.Ordinal))
                depth--;
            else if (!match.Value.EndsWith("/>", StringComparison.Ordinal))
                depth++;

            if (depth == 0)
                return text[start.Index..(match.Index + match.Length)];
        }

        return null;
    }

    private static string? SummarizeSequence(string block, string name)
    {
        if (!Regex.IsMatch(block, @"<(?:[\w.-]+:)?sequence\b")
            || Regex.IsMatch(block, @"<(?:[\w.-]+:)?(?:choice|restriction|extension|annotation|attribute|any|anyAttribute|group|all|simpleType|complexContent|simpleContent|list|union)\b")
            || Regex.IsMatch(block, @"<(?:[\w.-]+:)?complexType\s+\w"))
            return null;

        var elements = Regex.Matches(block, "<(?:[\\w.-]+:)?element\\b" + TagContent + ">")
            .Cast<Match>()
            .Skip(1)
            .ToArray();
        if (elements.Length == 0 || elements.Any(match => !match.Value.EndsWith("/>", StringComparison.Ordinal)))
            return null;

        var fields = elements.Select(match => Attributes(match.Value)).ToArray();
        if (fields.Any(field => !field.ContainsKey("name")))
            return null;

        var common = fields[0]
            .Where(item => item.Key != "name" && fields.All(field => field.GetValueOrDefault(item.Key) == item.Value))
            .ToDictionary(item => item.Key, item => item.Value, StringComparer.Ordinal);
        var rootAttributes = Attributes(block[..(block.IndexOf('>') + 1)]);
        var sequence = Regex.Match(block, "<(?:[\\w.-]+:)?sequence\\b" + TagContent + ">");
        var lines = new List<string>
        {
            "XSD element " + FormatAttributes(rootAttributes) + "; ordered sequence:",
            "Sequence attributes: " + FormatAttributes(Attributes(sequence.Value))
        };
        if (common.Count > 0)
            lines.Add("Attributes shared by every field: " + FormatAttributes(common));
        foreach (var field in fields)
            lines.Add(FormatAttributes(field.Where(item => !common.ContainsKey(item.Key))));

        return string.Join("\n", lines);
    }

    private static Dictionary<string, string> Attributes(string text)
    {
        return Regex.Matches(text, AttributePattern)
            .Cast<Match>()
            .GroupBy(match => match.Groups["key"].Value, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Groups["value"].Value, StringComparer.Ordinal);
    }

    private static string FormatAttributes(IEnumerable<KeyValuePair<string, string>> attributes)
    {
        return string.Join(" ", attributes.Select(item => $"{item.Key}=\"{item.Value}\""));
    }

    private static string Citation(string text)
    {
        var citation = Regex.Match(text, @"(?m)^\[(\d+)\]");
        var source = Regex.Match(text, @"(?m)^Source:[^\r\n]*");
        return (citation.Success ? citation.Value + "\n" : string.Empty)
            + (source.Success ? source.Value + "\n" : string.Empty);
    }
}
