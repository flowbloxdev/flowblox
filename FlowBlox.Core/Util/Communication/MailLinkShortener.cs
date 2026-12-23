using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace FlowBlox.Core.Util.Communication;

internal static class MailLinkShortener
{
    private const string Url = """https?://[^\s<>"'\[\]()]+""";
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private static readonly Regex MarkdownLink = new(
        $$"""\[(?!\s*(?:https?://|\]))(?<label>[^\]\r\n]+)\]\((?:<(?<target>{{Url}})>|(?<target>https?://(?:[^\s<>"'\[\]()]|\([^\s<>"'\[\]()]*\))+))\)""",
        Options);

    // When both the label and target are URLs, the last capture is the actual link target.
    private static readonly Regex WrappedUrl = new(
        $"""\[\s*(?<url>{Url})\s*\](?:\(\s*<?(?<url>{Url})>?\s*\))?|<(?<url>{Url})>""",
        Options);

    private static readonly Regex BareUrl = new(
        $"""\b{Url}(?<![.,;:!?])""",
        Options);

    internal static string ShortenText(string text)
    {
        var labels = MarkdownLink.Replace(text, match =>
        {
            var domain = GetDomainLabel(match.Groups["target"].Value);
            return domain == null ? match.Value : $"{match.Groups["label"].Value} ({domain})";
        });
        var unwrapped = WrappedUrl.Replace(labels, "${url}");
        return BareUrl.Replace(unwrapped, match =>
            GetDomainLabel(match.Value) ?? match.Value);
    }

    internal static string ShortenHtml(string html)
    {
        if (!html.Contains("http", StringComparison.OrdinalIgnoreCase))
            return html;

        using var document = new HtmlParser().ParseDocument(html);
        foreach (var anchor in document.QuerySelectorAll("a[href]"))
        {
            var domain = GetDomainLabel(anchor.GetAttribute("href"));
            if (domain == null)
                continue;

            var label = anchor.TextContent.Trim();
            var url = BareUrl.Match(label);
            if (label.Length == 0 || (url.Success && url.Length == label.Length))
                anchor.TextContent = domain;
            else
                anchor.AppendChild(document.CreateTextNode($" ({domain})"));

            anchor.RemoveAttribute("href");
        }

        foreach (var element in document.QuerySelectorAll("body, body *"))
        {
            if (element.LocalName is "script" or "style" or "textarea")
                continue;

            foreach (var text in element.ChildNodes.OfType<IText>())
                text.Data = ShortenText(text.Data);
        }

        return document.DocumentElement!.OuterHtml;
    }

    private static string? GetDomainLabel(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https") || string.IsNullOrEmpty(uri.Host))
            return null;

        var host = uri.Host;
        if (host.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
            host = host[4..];

        return $"{host}/...";
    }
}
