using FlowBlox.Core.Util.Communication;
using FlowBlox.Core.Util.Markup;

namespace FlowBloxTest.FlowBlocks.Communication;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class MailSignatureExcluderTests
{
    [TestMethod]
    [DataRow("<div id=\"Signature\">", "</div>")]
    [DataRow("<div id=\"x_Signature\">", "</div>")]
    [DataRow("<div data-smartmail=\"gmail_signature\">", "</div>")]
    [DataRow("<div class=\"gmail_signature\">", "</div>")]
    [DataRow("<pre class=\"moz-signature\">", "</pre>")]
    [DataRow("<div id=\"AppleMailSignature\">", "</div>")]
    [DataRow("<div class=\"protonmail_signature_block-proton\">", "</div>")]
    public void RemovesKnownHtmlSignaturesWithoutRemovingAdjacentContent(string open, string close)
    {
        var original = "<p>Current evidence</p>" + open + "Sender signature" + close
            + "<div data-smartmail=\"gmail_quote\">Quoted evidence</div><footer>Footer</footer>";
        var cleaned = new MailSignatureExcluder().ExcludeHtml(original, out var excluded);

        Assert.IsTrue(excluded);
        var text = HtmlTextExtractor.Extract(cleaned);
        StringAssert.Contains(text, "Current evidence");
        StringAssert.Contains(text, "Quoted evidence");
        StringAssert.Contains(text, "Footer");
        Assert.IsFalse(text.Contains("Sender signature", StringComparison.Ordinal));
    }

    [TestMethod]
    public void OnlySignatureFilterUsesTheExplicitPlainTextSeparator()
    {
        const string original = "Current evidence\n> Quoted evidence\n-- \nSignature";

        var cleaned = new MailSignatureExcluder().ExcludeText(original);

        Assert.AreEqual("Current evidence" + Environment.NewLine + "> Quoted evidence", cleaned);
        Assert.AreEqual(original, new MailFooterExcluder().ExcludeText(original));
    }
}
