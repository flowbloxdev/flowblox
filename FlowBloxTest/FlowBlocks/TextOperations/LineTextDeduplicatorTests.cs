using FlowBlox.Core.Util.TextCompression;

namespace FlowBloxTest.FlowBlocks.TextOperations;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class LineTextDeduplicatorTests
{
    [TestMethod]
    [DataRow("")]
    [DataRow("Only one short line")]
    [DataRow("12.50\n12.50\n12.50\n")]
    [DataRow("Case\ncase\nCASE\n")]
    public void LeavesUnprofitableOrDifferentTextUnchanged(string text)
    {

        Assert.AreEqual(text, Compress(text));
        Assert.AreEqual(text, Decompress(text));
    }

    [TestMethod]
    [DataRow("\n")]
    [DataRow("\r\n")]
    [DataRow("\r")]
    public void CompressesRepeatedSequencesAndRestoresExactWhitespaceAndOccurrences(string newline)
    {
        var shared = "  Shared technical instructions with punctuation: A < B & C.  " + newline
            + new string('x', 180) + newline;
        var text = "Source A: 17.50" + newline + shared
            + "Source B: 21.25" + newline + shared
            + "Source C: 8.00" + newline + shared + "Trailing text without newline";

        var compressed = Compress(text);

        Assert.IsLessThan(text.Length, compressed.Length);
        Assert.AreEqual(text, Decompress(compressed));
    }

    [TestMethod]
    public void SupportsPartialSequencesAndDifferentContinuationsWithoutNestedReferences()
    {
        var first = new string('a', 180) + "\n";
        var second = new string('b', 180) + "\n";
        var third = new string('c', 180) + "\n";
        var text = "Source A\n" + first + second + third
            + "Source B\n" + first + second + "Different continuation\n"
            + "Source C\n" + second + third + "Another continuation\n"
            + "Source D\n" + first + second + third;

        var compressed = Compress(text);

        Assert.IsLessThan(text.Length, compressed.Length);
        Assert.AreEqual(text, Decompress(compressed));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ReusesShorterPayloadPrefixAndKeepsEachContinuation(bool replaceLineBreaks)
    {
        var shared = "Shared notice " + new string('x', 240) + "\n";
        const string suffix = "Amount: 19.54 EUR\n";
        var text = "Source A\n" + shared + suffix + "End A\n"
            + "Source B\n" + shared + suffix + "End B\n"
            + "Source C\n" + shared + "End C\n"
            + "Source D\n" + shared + "End D\n";
        var options = new TextCompressionOutputOptions { ReplaceLineBreaks = replaceLineBreaks };
        var expected = replaceLineBreaks ? text.Replace('\n', ' ') : text;

        var compressed = LineTextDeduplicator.Compress(text, 160, default, options);

        StringAssert.Contains(compressed, "Blocks: 1\n");
        Assert.AreEqual(expected, Decompress(compressed));
    }

    [TestMethod]
    public void KeepsMixedLineEndingsUnicodeAndLiteralReferenceMarkers()
    {
        var shared = "Shared [[ref:1]] literal and Unicode: \u00e4\u00df\U0001F680\r\n"
            + new string('z', 220) + "\r";
        var text = "First\n" + shared + "Second\r\n" + shared + "Third\r" + shared;

        var compressed = Compress(text);

        Assert.IsLessThan(text.Length, compressed.Length);
        Assert.AreEqual(text, Decompress(compressed));
    }

    [TestMethod]
    public void CompressesRepeatedWordsOnOneLongLineAndPreservesAnUnbrokenUrl()
    {
        var shared = string.Concat(Enumerable.Repeat("common ", 35)) + "word ";
        var url = "https://example.test/" + new string('a', 280);
        var text = url + " " + shared + new string('b', 249) + " " + shared + "end";

        var compressed = Compress(text);

        Assert.IsLessThan(text.Length, compressed.Length);
        StringAssert.Contains(compressed, url);
        Assert.AreEqual(text, Decompress(compressed));
        Assert.AreEqual(text, LineTextDeduplicator.Compress(text, 160, default, maximumMatchLineLength: 0));
    }

    [TestMethod]
    public void EscapesInputThatAlreadyLooksLikeACompressedEnvelope()
    {
        var text = ReferencedTextFormat.Magic + "Literal: 4\ntext";

        Assert.AreEqual(text, Decompress(Compress(text)));
    }

    [TestMethod]
    public void CompressesTwoLongOccurrencesWithoutKeepingAnExtraOriginalCopy()
    {
        var shared = new string('p', 600) + "\n";
        var text = "Source A\n" + shared + "Source B\n" + shared;

        var compressed = Compress(text);

        Assert.IsLessThan(text.Length, compressed.Length);
        Assert.AreEqual(1, compressed.Split(shared, StringSplitOptions.None).Length - 1);
        Assert.AreEqual(text, Decompress(compressed));
    }

    [TestMethod]
    public void AdjacentShortAndLongLinesCountAsOneRepeatedSequence()
    {
        var shared = new string('a', 120) + "\n" + new string('b', 170) + "\n";
        var text = "Source A\n" + shared + "Source B\n" + shared;

        var compressed = Compress(text);

        Assert.IsLessThan(text.Length, compressed.Length);
        Assert.AreEqual(text, Decompress(compressed));
    }

    [TestMethod]
    public void DifferentAmountsAndCapitalizationStayAttachedToTheirOwnSources()
    {
        var shared = "Shared instructions\n" + new string('k', 230) + "\n";
        var text = "Source A: 10.00\n" + shared + "Source B: 10.01\n" + shared
            + "Source C: 10.00\n" + shared + "Different CASE\nDifferent case\n";

        var compressed = Compress(text);

        StringAssert.Contains(compressed, "Source A: 10.00");
        StringAssert.Contains(compressed, "Source B: 10.01");
        StringAssert.Contains(compressed, "Source C: 10.00");
        Assert.AreEqual(text, Decompress(compressed));
    }

    [TestMethod]
    public void RecompressionRemainsReversibleOneLayerAtATime()
    {
        var shared = new string('t', 240) + "\n";
        var text = "A\n" + shared + "B\n" + shared + "C\n" + shared;
        var once = Compress(text);
        var twice = Compress(once);

        Assert.AreEqual(once, Decompress(twice));
        Assert.AreEqual(text, Decompress(Decompress(twice)));
    }

    [TestMethod]
    public void RejectsTruncatedAndUnknownReferencesInsteadOfReturningPartialText()
    {
        var encoded = ReferencedTextFormat.Encode("[[ref:2]]", "[[ref:", ["Known text"]);

        Assert.ThrowsExactly<InvalidDataException>(() => Decompress(encoded));
        Assert.ThrowsExactly<InvalidDataException>(() => Decompress(encoded[..^1]));
        Assert.ThrowsExactly<InvalidDataException>(() => Decompress(ReferencedTextFormat.Magic));
    }

    [TestMethod]
    public void HonorsCancellationForCompressionAndDecompression()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.ThrowsExactly<OperationCanceledException>(() => Compress("Text", cancellation.Token));
        Assert.ThrowsExactly<OperationCanceledException>(() => Decompress("Text", cancellation.Token));
    }

    [TestMethod]
    public void RoundTripsDeterministicMixedContentWithOverlapsAndSmallDifferences()
    {
        var random = new Random(743);
        var lines = Enumerable.Range(0, 12)
            .Select(index => "Line " + index + ": " + new string((char)('a' + index), 45) + (index % 2 == 0 ? "\r\n" : "\n"))
            .ToArray();
        for (var sample = 0; sample < 100; sample++)
        {
            var text = string.Concat(Enumerable.Range(0, random.Next(5, 65))
                .Select(index => lines[random.Next(lines.Length)]));

            Assert.AreEqual(text, Decompress(Compress(text, minimumMatchCharacters: 40)), "Round trip failed for sample " + sample);
        }
    }
    private static string Compress(
        string text,
        CancellationToken cancellationToken = default,
        int minimumMatchCharacters = LineTextDeduplicator.DefaultMinimumMatchCharacters)
    {
        return LineTextDeduplicator.Compress(text, minimumMatchCharacters, cancellationToken);
    }

    private static string Decompress(string text, CancellationToken cancellationToken = default)
    {
        return ReferencedTextFormat.Decompress(text, cancellationToken);
    }
}
