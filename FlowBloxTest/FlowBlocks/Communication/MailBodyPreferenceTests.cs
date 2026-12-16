using FlowBlox.Core.Util.Communication;
using FlowBlox.Core.Util.Markup;
using MimeKit;

namespace FlowBloxTest.FlowBlocks.Communication;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class MailBodyPreferenceTests
{
    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(true, true)]
    public void ExcludersCanBeEnabledIndependently(bool excludeQuotes, bool excludeFooters)
    {
        var original = "<p>Current</p><blockquote>Previous</blockquote><footer>Footer</footer>";
        using var message = new MimeMessage { Body = new TextPart("html") { Text = original } };
        var cleaner = new MailContentCleaner(message, preferHtml: true);
        if (excludeQuotes)
            cleaner.Exclude(new MailQuotationExcluder());
        if (excludeFooters)
            cleaner.Exclude(new MailFooterExcluder());

        var cleaned = cleaner.GetCurrentContent();

        StringAssert.Contains(cleaned, "Current");
        Assert.AreEqual(!excludeQuotes, cleaned.Contains("Previous", StringComparison.Ordinal));
        Assert.AreEqual(!excludeFooters, cleaned.Contains("Footer", StringComparison.Ordinal));
        Assert.AreEqual(original, message.HtmlBody);
    }

    [TestMethod]
    public void HtmlPreferencePreservesVisibilityAndEntitiesForDownstreamTextExtraction()
    {
        using var message = new MimeMessage
        {
            Body = new TextPart("html")
            {
                Text = "<html><head><title>Hidden title</title></head><body>"
                    + "<div style=\"display:none\">Invisible preheader padding</div>"
                    + "<p>Current &amp; readable &lt;example&gt;</p>"
                    + "<blockquote>Old quoted evidence</blockquote></body></html>"
            }
        };

        var html = ExcludeQuotations(message, preferHtml: true);
        var text = HtmlTextExtractor.Extract(html);

        StringAssert.Contains(html, "display:none");
        Assert.AreEqual("Current & readable <example>", text);
    }

    [TestMethod]
    public void HtmlPreferenceKeepsTheOriginalPlainAlternativeAndRemovesHtmlQuotedHistory()
    {
        using var message = new MimeMessage
        {
            Body = new MultipartAlternative
            {
                new TextPart("plain") { Text = "Plain alternative with tracking links" },
                new TextPart("html") { Text = "<p>Current evidence</p><blockquote>Old quoted evidence</blockquote>" }
            }
        };

        var current = ExcludeQuotations(message, preferHtml: true);

        StringAssert.Contains(current, "Current evidence");
        Assert.IsFalse(current.Contains("Old quoted evidence", StringComparison.Ordinal));
        Assert.AreEqual("Plain alternative with tracking links", MailContentCleaner.GetOriginalContent(message));
    }

    [TestMethod]
    public void HtmlPreferenceUsesHtmlEvenWithoutQuotationMarkers()
    {
        using var message = new MimeMessage
        {
            Body = new MultipartAlternative
            {
                new TextPart("plain") { Text = "Plain alternative" },
                new TextPart("html") { Text = "<p>HTML evidence</p>" }
            }
        };

        Assert.AreEqual("Plain alternative", ExcludeQuotations(message));
        StringAssert.Contains(ExcludeQuotations(message, preferHtml: true), "HTML evidence");
    }

    [TestMethod]
    public void HtmlPreferenceFallsBackToPlainTextWhenHtmlIsUnavailable()
    {
        using var message = new MimeMessage
        {
            Body = new TextPart("plain") { Text = "Current evidence\n> Quoted history" }
        };

        Assert.AreEqual("Current evidence", ExcludeQuotations(message, preferHtml: true));
    }

    private static string ExcludeQuotations(MimeMessage message, bool preferHtml = false)
    {
        var cleaner = new MailContentCleaner(message, preferHtml);
        cleaner.Exclude(new MailQuotationExcluder());
        return cleaner.GetCurrentContent();
    }
}
