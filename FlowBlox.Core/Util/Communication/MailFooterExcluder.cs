using MimeKit.Text;

namespace FlowBlox.Core.Util.Communication;

/// <summary>
/// Removes explicitly marked footer and disclaimer regions.
/// </summary>
internal sealed class MailFooterExcluder : MailContentExcluder
{
    private static readonly HashSet<string> FooterMarkers = new(StringComparer.OrdinalIgnoreCase)
    {
        "footer",
        "disclaimer",
        "email-footer",
        "email_footer",
        "mail-footer",
        "mail_footer",
        "message-footer",
        "message_footer",
        "legal-disclaimer"
    };

    public override string ExcludeText(string text) => text;

    protected override bool ShouldExclude(HtmlTagToken tag)
    {
        if (tag.Name.Equals("footer", StringComparison.OrdinalIgnoreCase) ||
            HasClassOrIdMarker(tag, FooterMarkers))
            return true;

        return tag.Attributes.Any(attribute =>
        {
            if (!attribute.Name.Equals("role", StringComparison.OrdinalIgnoreCase))
                return false;

            var roles = (attribute.Value ?? string.Empty)
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

            return roles.Contains("contentinfo", StringComparer.OrdinalIgnoreCase);
        });
    }
}
