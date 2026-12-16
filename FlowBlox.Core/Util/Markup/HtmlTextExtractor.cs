using System.Text;
using System.Text.RegularExpressions;
using MimeKit.Text;
using FlowBlox.Core.Enums;

namespace FlowBlox.Core.Util.Markup;

/// <summary>
/// Extracts readable HTML text without loading external content or executing scripts.
/// Plain text and non-HTML markup pass through unchanged.
/// </summary>
public static class HtmlTextExtractor
{
    private static readonly HashSet<string> BlockElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "address", "article", "aside", "blockquote", "br", "caption", "dd", "div", "dl", "dt",
        "fieldset", "figcaption", "figure", "footer", "form", "h1", "h2", "h3", "h4", "h5", "h6",
        "header", "hr", "li", "main", "nav", "ol", "p", "pre", "section", "table", "tr", "ul"
    };

    private static readonly HashSet<string> VoidElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "param", "source", "track", "wbr"
    };

    public static string Extract(
        string? value,
        NonHtmlBehavior nonHtmlBehavior = NonHtmlBehavior.KeepOriginal,
        string? contentType = null)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        if (!HtmlContentDetector.IsHtml(value, contentType))
        {
            return nonHtmlBehavior == NonHtmlBehavior.ReturnEmpty ? string.Empty : value;
        }

        using var input = new StringReader(value);
        var tokenizer = new HtmlTokenizer(input) { DecodeCharacterReferences = true };
        var output = new StringBuilder();
        var elements = new List<string>();
        var hiddenAtDepth = -1;

        while (tokenizer.ReadNextToken(out var token))
        {
            if (token is HtmlTagToken tag)
            {
                var name = tag.Name.ToLowerInvariant();
                if (tag.IsEndTag)
                {
                    var openingIndex = elements.LastIndexOf(name);
                    if (openingIndex >= 0)
                    {
                        elements.RemoveRange(openingIndex, elements.Count - openingIndex);
                        if (hiddenAtDepth >= elements.Count)
                            hiddenAtDepth = -1;
                    }
                }

                if (hiddenAtDepth < 0 && !tag.IsEndTag && IsHidden(tag))
                    hiddenAtDepth = elements.Count;

                var isVoid = tag.IsEmptyElement || VoidElements.Contains(name);
                if (!tag.IsEndTag && !isVoid)
                    elements.Add(name);

                if (hiddenAtDepth >= 0)
                {
                    if (isVoid && hiddenAtDepth == elements.Count)
                        hiddenAtDepth = -1;
                    continue;
                }

                if (BlockElements.Contains(name))
                    output.AppendLine();
                else if (tag.IsEndTag && (name is "td" or "th"))
                    output.Append('\t');
                continue;
            }

            if (hiddenAtDepth < 0 && token is HtmlDataToken data)
                output.Append(elements.Contains("pre") ? data.Data : Regex.Replace(data.Data, @"\s+", " "));
        }

        var lines = output.ToString().Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(line => Regex.Replace(line, @"[^\S\r\n\t]+", " ").Trim())
            .Where(line => line.Length > 0);
        return string.Join(Environment.NewLine, lines);
    }

    private static bool IsHidden(HtmlTagToken tag)
    {
        if (tag.Name.ToLowerInvariant() is "head" or "script" or "style" or "template" or "noscript")
            return true;

        foreach (var attribute in tag.Attributes)
        {
            if (attribute.Name.Equals("hidden", StringComparison.OrdinalIgnoreCase))
                return true;
            if (attribute.Name.Equals("aria-hidden", StringComparison.OrdinalIgnoreCase)
                && string.Equals(attribute.Value, "true", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (attribute.Name.Equals("style", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(attribute.Value)
                && Regex.IsMatch(attribute.Value, @"(?:^|;)\s*(?:display\s*:\s*none|visibility\s*:\s*(?:hidden|collapse))\s*(?:!important\s*)?(?:;|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            {
                return true;
            }
        }

        return false;
    }
}
