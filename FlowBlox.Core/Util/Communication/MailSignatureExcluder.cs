using MimeKit.Text;

namespace FlowBlox.Core.Util.Communication;

/// <summary>
/// Removes explicit HTML signature markers and the standard plain text signature separator.
/// </summary>
internal sealed class MailSignatureExcluder : MailContentExcluder
{
    private static readonly HashSet<string> SignatureMarkers = new(StringComparer.OrdinalIgnoreCase)
    {
        "signature",
        "email-signature",
        "gmail_signature",
        "moz-signature",
        "x_signature",
        "AppleMailSignature",
        "protonmail_signature_block",
        "protonmail_signature_block-proton"
    };

    public override string ExcludeText(string text)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var signatureIndex = Array.IndexOf(lines, "-- ");
        return signatureIndex < 0
            ? text
            : string.Join(Environment.NewLine, lines.Take(signatureIndex)).TrimEnd();
    }

    protected override bool ShouldExclude(HtmlTagToken tag) =>
        HasClassOrIdMarker(tag, SignatureMarkers)
        || tag.Attributes.Any(attribute => attribute.Name.Equals("data-smartmail", StringComparison.OrdinalIgnoreCase)
            && string.Equals(attribute.Value, "gmail_signature", StringComparison.OrdinalIgnoreCase));
}
