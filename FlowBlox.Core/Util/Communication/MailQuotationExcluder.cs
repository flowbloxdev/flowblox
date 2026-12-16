using MimeKit.Text;

namespace FlowBlox.Core.Util.Communication;

/// <summary>
/// Removes explicit reply quote containers and plain-text quotation prefixes.
/// </summary>
internal sealed class MailQuotationExcluder : MailContentExcluder
{
    public override string ExcludeText(string text)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var kept = new List<string>();
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index].Trim();
            if (line.StartsWith('>'))
                continue;

            kept.Add(lines[index]);
        }

        return string.Join(Environment.NewLine, kept).Trim();
    }

    protected override bool ShouldExclude(HtmlTagToken tag)
    {
        var classes = tag.Attributes
            .FirstOrDefault(attribute => attribute.Name.Equals("class", StringComparison.OrdinalIgnoreCase))?.Value
            ?? string.Empty;

        return tag.Id == HtmlTagId.BlockQuote
            || classes.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .Any(value => value is "gmail_quote" or "yahoo_quoted" or "moz-cite-prefix");
    }

    protected override bool EndsContent(HtmlTagToken tag)
    {
        var id = tag.Attributes
            .FirstOrDefault(attribute => attribute.Name.Equals("id", StringComparison.OrdinalIgnoreCase))?.Value;

        return string.Equals(id, "divRplyFwdMsg", StringComparison.OrdinalIgnoreCase);
    }
}
