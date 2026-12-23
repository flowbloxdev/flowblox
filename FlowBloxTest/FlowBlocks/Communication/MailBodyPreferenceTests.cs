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
    [DataRow(true, true)]
    public void LinkShorteningPreservesLabelsAndOriginalMessage(bool shortenLinks, bool preferHtml)
    {
        const string plain = "[Order details](https://www.example.test/order?id=42) [https://www.example.test](https://www.example.test) http://shop.example.test/p.";
        const string html = """
            <p><a href="https://www.example.test/order?id=42"><strong>Order details</strong></a>
            <a href="https://www.example.test">https://www.example.test</a> http://shop.example.test/p.
            <a href="/relative">Relative link</a></p>
            """;
        using var message = new MimeMessage
        {
            Body = new MultipartAlternative
            {
                new TextPart("plain") { Text = plain },
                new TextPart("html") { Text = html }
            }
        };
        var cleaner = new MailContentCleaner(message, preferHtml);

        var current = cleaner.GetCurrentContent(shortenLinks);

        Assert.AreEqual(plain, MailContentCleaner.GetOriginalContent(message));
        Assert.AreEqual(html, message.HtmlBody);
        if (!shortenLinks)
        {
            Assert.AreEqual(plain, current);
            return;
        }

        var readable = preferHtml ? HtmlTextExtractor.Extract(current) : current;
        StringAssert.Contains(readable, "Order details (example.test/...) example.test/... shop.example.test/...");
        Assert.IsFalse(current.Contains("https://", StringComparison.Ordinal));
        Assert.IsFalse(current.Contains("http://", StringComparison.Ordinal));
        if (preferHtml)
        {
            StringAssert.Contains(current, "<strong>Order details</strong>");
            StringAssert.Contains(current, "href=\"/relative\"");
        }
    }

    [TestMethod]
    public void ShortensLinksInHtmlFallbackAfterRemovingQuotedHistory()
    {
        using var message = new MimeMessage
        {
            Body = new TextPart("html")
            {
                Text = "<p><a href=\"https://www.example.test/order\">https://www.example.test/order</a></p>"
                    + "<blockquote>https://old.example.test/</blockquote>"
            }
        };
        var cleaner = new MailContentCleaner(message);
        cleaner.Exclude(new MailQuotationExcluder());

        Assert.AreEqual("example.test/...", cleaner.GetCurrentContent(shortenLinks: true));
    }

    [TestMethod]
    [DataRow(false, false, false)]
    [DataRow(true, false, false)]
    [DataRow(false, true, false)]
    [DataRow(false, false, true)]
    [DataRow(true, true, true)]
    public void ExcludersCanBeEnabledIndependently(bool excludeQuotes, bool excludeFooters, bool excludeSignatures)
    {
        var original = "<p>Current</p><blockquote>Previous</blockquote><footer>Footer</footer><div class=\"signature\">Signature</div>";
        using var message = new MimeMessage { Body = new TextPart("html") { Text = original } };
        var cleaner = new MailContentCleaner(message, preferHtml: true);
        if (excludeQuotes)
            cleaner.Exclude(new MailQuotationExcluder());
        if (excludeFooters)
            cleaner.Exclude(new MailFooterExcluder());
        if (excludeSignatures)
            cleaner.Exclude(new MailSignatureExcluder());

        var cleaned = cleaner.GetCurrentContent();

        StringAssert.Contains(cleaned, "Current");
        Assert.AreEqual(!excludeQuotes, cleaned.Contains("Previous", StringComparison.Ordinal));
        Assert.AreEqual(!excludeFooters, cleaned.Contains("Footer", StringComparison.Ordinal));
        Assert.AreEqual(!excludeSignatures, cleaned.Contains("Signature", StringComparison.Ordinal));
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
