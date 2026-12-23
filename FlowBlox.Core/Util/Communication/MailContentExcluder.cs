using MimeKit.Text;

namespace FlowBlox.Core.Util.Communication;

/// <summary>
/// Provides structural HTML filtering shared by independent mail content excluders.
/// </summary>
internal abstract class MailContentExcluder
{
    public abstract string ExcludeText(string text);

    protected abstract bool ShouldExclude(HtmlTagToken tag);

    protected static bool HasClassOrIdMarker(HtmlTagToken tag, HashSet<string> markers)
    {
        foreach (var attribute in tag.Attributes)
        {
            var isClassOrId = attribute.Name.Equals("class", StringComparison.OrdinalIgnoreCase) || 
                              attribute.Name.Equals("id", StringComparison.OrdinalIgnoreCase);

            if (!isClassOrId || string.IsNullOrEmpty(attribute.Value))
                continue;

            var tokens = attribute.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Any(markers.Contains))
                return true;
        }

        return false;
    }


    protected virtual bool EndsContent(HtmlTagToken tag)
    {
        return false;
    }

    public string ExcludeHtml(string html, out bool foundExcludedSection, bool preserveMarkup = true)
    {
        foundExcludedSection = false;
        using var input = new StringReader(html);
        using var output = new StringWriter();
        var tokenizer = new HtmlTokenizer(input) { DecodeCharacterReferences = !preserveMarkup };
        string? skippedTag = null;
        var depth = 0;

        while (tokenizer.ReadNextToken(out var token))
        {
            if (token is HtmlTagToken tag)
            {
                if (skippedTag != null)
                {
                    if (tag.Name.Equals(skippedTag, StringComparison.OrdinalIgnoreCase))
                    {
                        if (tag.IsEndTag)
                            depth--;
                        else if (!tag.IsEmptyElement)
                            depth++;
                    }
                    if (depth == 0)
                        skippedTag = null;
                    continue;
                }

                if (!tag.IsEndTag)
                {
                    if (EndsContent(tag))
                    {
                        foundExcludedSection = true;
                        break;
                    }

                    var excludedSection = ShouldExclude(tag);
                    if (tag.Id == HtmlTagId.Script || tag.Id == HtmlTagId.Style || excludedSection)
                    {
                        if (excludedSection)
                            foundExcludedSection = true;

                        if (!tag.IsEmptyElement)
                        {
                            skippedTag = tag.Name;
                            depth = 1;
                        }
                        continue;
                    }
                }

                if (!preserveMarkup && tag.Name.ToLowerInvariant() is "br" or "p" or "div" or "li" or "tr" or "table" or "hr" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6")
                    output.WriteLine();
            }

            if (skippedTag == null)
            {
                if (preserveMarkup)
                    token.WriteTo(output);
                else if (token is HtmlDataToken data)
                    output.Write(data.Data);
            }
        }

        return output.ToString();
    }
}
