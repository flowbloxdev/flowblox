using MimeKit;
using MimeKit.Text;

namespace FlowBlox.Core.Util.Markup;

/// <summary>
/// Uses an explicit media type when supplied, otherwise conservatively identifies HTML
/// signatures at the start of the input and recognized HTML fragment elements.
/// This is content detection, not HTML validation or a security boundary.
/// </summary>
public static class HtmlContentDetector
{
    private static readonly string[] HtmlSignatures =
    [
        "<!DOCTYPE HTML", "<HTML", "<HEAD", "<SCRIPT", "<IFRAME", "<H1", "<DIV", "<FONT",
        "<TABLE", "<A", "<STYLE", "<TITLE", "<B", "<BODY", "<BR", "<P"
    ];

    public static bool IsHtml(string? value, string? contentType = null)
    {
        if (!string.IsNullOrWhiteSpace(contentType) && ContentType.TryParse(contentType, out var mediaType))
        {
            if (mediaType.IsMimeType("text", "html") || mediaType.IsMimeType("application", "xhtml+xml"))
                return true;
            if (!mediaType.IsMimeType("application", "octet-stream"))
                return false;
        }

        if (string.IsNullOrWhiteSpace(value))
            return false;

        var start = 0;
        while (start < value.Length && (char.IsWhiteSpace(value[start]) || value[start] == '\uFEFF'))
            start++;
        var header = value.AsSpan(start);
        if (header.StartsWith("<!--", StringComparison.Ordinal))
            return true;

        // WHATWG MIME sniffing signatures, with their required tag terminator.
        foreach (var signature in HtmlSignatures)
        {
            if (header.StartsWith(signature, StringComparison.OrdinalIgnoreCase)
                && header.Length > signature.Length
                && header[signature.Length] is ' ' or '>')
            {
                return true;
            }
        }

        if (header.IsEmpty || header[0] != '<' || header.StartsWith("<?", StringComparison.Ordinal))
            return false;

        // Extend document signatures for fragments such as <span>, <section> and <br/>.
        using var input = new StringReader(value[start..]);
        var tokenizer = new HtmlTokenizer(input);
        return tokenizer.ReadNextToken(out var token)
            && token is HtmlTagToken tag
            && !tag.IsEndTag
            && tag.Id != HtmlTagId.Unknown
            && !tag.Name.Contains(':');
    }
}
