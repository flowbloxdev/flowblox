using FlowBlox.Core.Util.Communication;
using FlowBlox.Core.Util.Markup;
using MimeKit;

namespace FlowBloxTest.FlowBlocks.Communication;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class MailFooterExcluderTests
{
    [TestMethod]
    [DataRow("<footer>", "</footer>")]
    [DataRow("<div role=\"contentinfo\">", "</div>")]
    [DataRow("<div class=\"small disclaimer\">", "</div>")]
    [DataRow("<div id=\"signature\">", "</div>")]
    public void RemovesMarkedSectionsWithoutRemovingAdjacentEvidence(string openingTag, string closingTag)
    {
        var original = "<p>Evidence: 37 units</p>" + openingTag
            + "<div>Repeated legal text</div>" + closingTag
            + "<p>Additional evidence</p><blockquote>Quoted evidence</blockquote>";
        using var message = new MimeMessage { Body = new TextPart("html") { Text = original } };

        var excluder = new MailFooterExcluder();
        var cleaned = excluder.ExcludeHtml(message.HtmlBody, out var excluded);
        Assert.IsTrue(excluded);

        var text = HtmlTextExtractor.Extract(cleaned);
        StringAssert.Contains(text, "Evidence: 37 units");
        StringAssert.Contains(text, "Additional evidence");
        StringAssert.Contains(text, "Quoted evidence");
        Assert.IsFalse(text.Contains("Repeated legal text", StringComparison.Ordinal));
        Assert.AreEqual(original, MailContentCleaner.GetOriginalContent(message));
    }

    [TestMethod]
    public void PreservesUnmarkedLegalTextFootnotesAndSimilarAttributeNames()
    {
        using var message = new MimeMessage
        {
            Body = new TextPart("html")
            {
                Text = "<p>Legal information</p><p>[1] Relevant footnote</p>"
                    + "<div class=\"footer-reference\">Reference content</div>"
            }
        };

        var cleaned = new MailFooterExcluder().ExcludeHtml(message.HtmlBody, out var excluded);
        Assert.IsFalse(excluded);

        Assert.AreEqual(message.HtmlBody, cleaned);
    }

    [TestMethod]
    public void PlainTextUsesOnlyTheExplicitSignatureDelimiter()
    {
        using var message = new MimeMessage
        {
            Body = new TextPart("plain") { Text = "Current evidence\n> Quoted evidence\n-- \nSignature" }
        };

        var cleaned = new MailFooterExcluder().ExcludeText(message.TextBody);

        Assert.AreEqual("Current evidence" + Environment.NewLine + "> Quoted evidence", cleaned);
        StringAssert.Contains(message.TextBody, "Signature");
    }
}
