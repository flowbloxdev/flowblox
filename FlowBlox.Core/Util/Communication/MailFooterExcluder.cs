using MimeKit.Text;

namespace FlowBlox.Core.Util.Communication;

/// <summary>
/// Removes explicitly marked footer, disclaimer and signature regions.
/// </summary>
internal sealed class MailFooterExcluder : MailContentExcluder
{
    public override string ExcludeText(string text)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var signatureIndex = Array.FindIndex(lines, line => line == "-- ");
        return signatureIndex < 0
            ? text
            : string.Join(Environment.NewLine, lines.Take(signatureIndex)).TrimEnd();
    }

    protected override bool ShouldExclude(HtmlTagToken tag)
    {
        if (tag.Name.Equals("footer", StringComparison.OrdinalIgnoreCase))
            return true;

        foreach (var attribute in tag.Attributes)
        {
            var value = attribute.Value ?? string.Empty;
            if (attribute.Name.Equals("role", StringComparison.OrdinalIgnoreCase) && 
                value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Contains("contentinfo", StringComparer.OrdinalIgnoreCase))
            {
                return true;
            }

            if (!attribute.Name.Equals("id", StringComparison.OrdinalIgnoreCase) && 
                !attribute.Name.Equals("class", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var markers = value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (markers.Any(marker => marker.Equals("footer", StringComparison.OrdinalIgnoreCase) || 
                marker.Equals("disclaimer", StringComparison.OrdinalIgnoreCase) || 
                marker.Equals("signature", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
    }

}
