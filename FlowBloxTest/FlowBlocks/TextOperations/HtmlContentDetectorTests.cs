using FlowBlox.Core.Enums;
using FlowBlox.Core.Util.Markup;

namespace FlowBloxTest.FlowBlocks.TextOperations;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class HtmlContentDetectorTests
{
    [TestMethod]
    [DataRow("\uFEFF \r\n<!DOCTYPE hTmL><html>content</html>")]
    [DataRow("<p>First<p>Second<br>third")]
    [DataRow("<section><span>Visible fragment</span></section>")]
    [DataRow("<br/>")]
    public void DocumentSignaturesAndFragmentsAreDetectedWithoutRequiringXml(string text)
    {
        Assert.IsTrue(HtmlContentDetector.IsHtml(text));
    }

    [TestMethod]
    [DataRow("Explain the literal <div> tag in this example.")]
    [DataRow("```html\n<p>Example</p>\n```")]
    [DataRow("<s:element name=\"Sample\" type=\"s:string\"/>")]
    [DataRow("<paragraph>Custom XML content</paragraph>")]
    [DataRow("&lt;p&gt;Encoded example&lt;/p&gt;")]
    [DataRow("<preamble>Not a paragraph tag</preamble>")]
    public void PlainTextExamplesAndNonHtmlMarkupAreNotSniffedAsHtml(string text)
    {
        Assert.IsFalse(HtmlContentDetector.IsHtml(text));
    }

    [TestMethod]
    public void ExplicitContentTypeOverridesSniffingInBothDirections()
    {
        Assert.IsFalse(HtmlContentDetector.IsHtml("<p>Literal example</p>", "text/plain; charset=utf-8"));
        Assert.IsFalse(HtmlContentDetector.IsHtml("<div>XML example</div>", "application/xml"));
        Assert.IsTrue(HtmlContentDetector.IsHtml("Text before <b>HTML</b>", "text/html; charset=utf-8"));
        Assert.IsTrue(HtmlContentDetector.IsHtml("<?xml version='1.0'?><html/>", "application/xhtml+xml"));
        Assert.IsTrue(HtmlContentDetector.IsHtml("<p>Content</p>", "application/octet-stream"));
    }

    [TestMethod]
    public void NonHtmlBehaviorControlsFallbackWithoutReturningStrippedHtml()
    {
        const string original = "Explain <div> without removing the example.";

        Assert.AreEqual(original, HtmlTextExtractor.Extract(original, NonHtmlBehavior.KeepOriginal));
        Assert.AreEqual(string.Empty, HtmlTextExtractor.Extract(original, NonHtmlBehavior.ReturnEmpty));
        Assert.AreEqual("Visible", HtmlTextExtractor.Extract("<p>Visible</p>", NonHtmlBehavior.ReturnEmpty));
        Assert.AreEqual(string.Empty, HtmlTextExtractor.Extract("<script>hidden()</script>", NonHtmlBehavior.KeepOriginal));
    }
}
