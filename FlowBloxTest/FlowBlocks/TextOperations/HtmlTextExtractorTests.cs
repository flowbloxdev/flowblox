using FlowBlox.Core.Util.Markup;

namespace FlowBloxTest.FlowBlocks.TextOperations;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class HtmlTextExtractorTests
{
    [TestMethod]
    public void EmptyStyleAndAriaAttributesDoNotHideReadableContentOrThrow()
    {
        var text = HtmlTextExtractor.Extract("<p style aria-hidden>Readable content</p><p hidden>Hidden content</p>");

        Assert.AreEqual("Readable content", text);
    }

    [TestMethod]
    public void ReadableTextRetainsParagraphsListsAndTableRelationships()
    {
        const string html = "<html><head><title>Presentation</title></head><body>"
            + "<h2>Measurements</h2><table><tr><th>Sensor</th><th>Value</th></tr>"
            + "<tr><td>Alpha</td><td>24.90&nbsp;kg</td></tr></table>"
            + "<ul><li>First item</li><li>Second &amp; final item</li></ul></body></html>";

        var result = HtmlTextExtractor.Extract(html);

        StringAssert.Contains(result, "Alpha\t24.90 kg");
        StringAssert.Contains(result, "First item" + Environment.NewLine + "Second & final item");
        Assert.IsFalse(result.Contains('<'));
        Assert.IsFalse(result.Contains("Presentation", StringComparison.Ordinal));
    }

    [TestMethod]
    public void HiddenNestedContentDoesNotLeakOrHideFollowingVisibleText()
    {
        const string html = "<div>Before <span hidden><b>Secret</b><img src='no-network'/></span> after</div>"
            + "<div aria-hidden='true'>Tracking</div><p style='display: none !important'>Hidden preview</p>"
            + "<div style='visibility:hidden'>Hidden details</div><p>Visible result</p>";

        var result = HtmlTextExtractor.Extract(html);

        StringAssert.Contains(result, "Before after");
        StringAssert.Contains(result, "Visible result");
        Assert.IsFalse(result.Contains("Secret", StringComparison.Ordinal));
        Assert.IsFalse(result.Contains("Tracking", StringComparison.Ordinal));
        Assert.IsFalse(result.Contains("Hidden", StringComparison.Ordinal));
    }

    [TestMethod]
    public void ScriptsStylesTemplatesAndCommentsAreExcluded()
    {
        const string html = "<div><!--comment--><style>.secret { display:block }</style>"
            + "<script>network('tracking');</script><template>Unused template</template><noscript>Fallback</noscript>"
            + "<p>Evidence</p></div>";

        Assert.AreEqual("Evidence", HtmlTextExtractor.Extract(html));
    }

    [TestMethod]
    public void EncodedTechnicalExamplesAreDecodedOnceAndRemainReadable()
    {
        const string html = "<pre>&lt;schema name=&quot;Example&quot;&gt;\n&lt;field name=&quot;Value&quot;/&gt;\n&lt;/schema&gt;</pre>"
            + "<p>Use &amp;lt; to write an encoded delimiter.</p>";

        var result = HtmlTextExtractor.Extract(html);

        StringAssert.Contains(result, "<schema name=\"Example\">" + Environment.NewLine + "<field name=\"Value\"/>");
        StringAssert.Contains(result, "Use &lt; to write an encoded delimiter.");
    }

    [TestMethod]
    [DataRow("First line\r\nSecond line: 2 < 5 & 10 > 3")]
    [DataRow("<s:element name=\"CreateExample\" type=\"ExampleInput\" minOccurs=\"1\"/>")]
    [DataRow("Keep literal &lt;examples&gt; and source formatting.\n\n  Indented text.")]
    public void NonHtmlInputPassesThroughWithoutChangingItsMeaningOrFormatting(string text)
    {
        Assert.AreEqual(text, HtmlTextExtractor.Extract(text));
    }

    [TestMethod]
    public void MalformedFragmentStillProducesSeparatedReadableText()
    {
        var result = HtmlTextExtractor.Extract("<p>First<br>second<p>Third &amp; fourth");

        Assert.AreEqual(string.Join(Environment.NewLine, "First", "second", "Third & fourth"), result);
    }
}
