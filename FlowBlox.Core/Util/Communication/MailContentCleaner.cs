using MimeKit;
using FlowBlox.Core.Util.Markup;

namespace FlowBlox.Core.Util.Communication;

/// <summary>
/// Applies independent exclusions while retaining MIME alternatives and the original message.
/// </summary>
internal sealed class MailContentCleaner
{
    private readonly MimeMessage _message;
    private readonly bool _preferHtml;
    private readonly List<MailContentExcluder> _excluders = new();

    public MailContentCleaner(MimeMessage message, bool preferHtml = false)
    {
        _message = message;
        _preferHtml = preferHtml;
    }

    public static string GetOriginalContent(MimeMessage message) =>
        message.TextBody ??
        message.HtmlBody ??
        message.Body?.ToString() ?? string.Empty;

    public void Exclude(MailContentExcluder excluder)
    {
        _excluders.Add(excluder);
    }

    public string GetCurrentContent(bool shortenLinks = false)
    {
        var text = _message.TextBody;
        var html = _message.HtmlBody;
        var hasExcludedHtml = false;

        if (html != null)
        {
            for (var index = 0; index < _excluders.Count; index++)
            {
                var excluder = _excluders[index];
                var preserveMarkup = shortenLinks || _preferHtml || index < _excluders.Count - 1;
                html = excluder.ExcludeHtml(html, out var foundExcludedSection, preserveMarkup);
                hasExcludedHtml |= foundExcludedSection;
            }

            if (_preferHtml)
                return shortenLinks ? MailLinkShortener.ShortenHtml(html) : html;

            if (hasExcludedHtml || text == null)
            {
                text = shortenLinks
                    ? HtmlTextExtractor.Extract(MailLinkShortener.ShortenHtml(html), contentType: "text/html")
                    : html;
            }
        }

        text ??= GetOriginalContent(_message);
        foreach (var excluder in _excluders)
        {
            text = excluder.ExcludeText(text);
        }

        return shortenLinks ? MailLinkShortener.ShortenText(text) : text;
    }
}
