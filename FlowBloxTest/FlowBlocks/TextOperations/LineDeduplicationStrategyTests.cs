using FlowBlox.Core.Models.Components.Text;
using FlowBlox.Core.Util.TextCompression;

namespace FlowBloxTest.FlowBlocks.TextOperations;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class LineDeduplicationStrategyTests
{
    [TestMethod]
    [DataRow("")]
    [DataRow("Only one short line")]
    [DataRow("12.50\n12.50\n12.50\n")]
    [DataRow("Case\ncase\nCASE\n")]
    public void LeavesUnprofitableOrDifferentTextUnchanged(string text)
    {
        var strategy = new LineDeduplicationStrategy();

        Assert.AreEqual(text, strategy.Compress(text));
        Assert.AreEqual(text, strategy.Decompress(text));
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
        var strategy = new LineDeduplicationStrategy();

        var compressed = strategy.Compress(text);

        Assert.IsLessThan(text.Length, compressed.Length);
        Assert.AreEqual(text, new LineDeduplicationStrategy().Decompress(compressed));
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
        var strategy = new LineDeduplicationStrategy();

        var compressed = strategy.Compress(text);

        Assert.IsLessThan(text.Length, compressed.Length);
        Assert.AreEqual(text, strategy.Decompress(compressed));
    }

    [TestMethod]
    public void KeepsMixedLineEndingsUnicodeAndLiteralReferenceMarkers()
    {
        var shared = "Shared [[ref:1]] literal and Unicode: \u00e4\u00df\U0001F680\r\n"
            + new string('z', 220) + "\r";
        var text = "First\n" + shared + "Second\r\n" + shared + "Third\r" + shared;
        var strategy = new LineDeduplicationStrategy();

        var compressed = strategy.Compress(text);

        Assert.IsLessThan(text.Length, compressed.Length);
        Assert.AreEqual(text, strategy.Decompress(compressed));
    }

    [TestMethod]
    public void EscapesInputThatAlreadyLooksLikeACompressedEnvelope()
    {
        var strategy = new LineDeduplicationStrategy();
        var text = ReferencedTextFormat.Magic + "Literal: 4\ntext";

        Assert.AreEqual(text, strategy.Decompress(strategy.Compress(text)));
    }

    [TestMethod]
    public void CompressesTwoLongOccurrencesWithoutKeepingAnExtraOriginalCopy()
    {
        var shared = new string('p', 600) + "\n";
        var text = "Source A\n" + shared + "Source B\n" + shared;
        var strategy = new LineDeduplicationStrategy();

        var compressed = strategy.Compress(text);

        Assert.IsLessThan(text.Length, compressed.Length);
        Assert.AreEqual(1, compressed.Split(shared, StringSplitOptions.None).Length - 1);
        Assert.AreEqual(text, strategy.Decompress(compressed));
    }

    [TestMethod]
    public void AdjacentShortAndLongLinesCountAsOneRepeatedSequence()
    {
        var shared = new string('a', 120) + "\n" + new string('b', 170) + "\n";
        var text = "Source A\n" + shared + "Source B\n" + shared;
        var strategy = new LineDeduplicationStrategy();

        var compressed = strategy.Compress(text);

        Assert.IsLessThan(text.Length, compressed.Length);
        Assert.AreEqual(text, strategy.Decompress(compressed));
    }

    [TestMethod]
    public void DifferentAmountsAndCapitalizationStayAttachedToTheirOwnSources()
    {
        var shared = "Shared instructions\n" + new string('k', 230) + "\n";
        var text = "Source A: 10.00\n" + shared + "Source B: 10.01\n" + shared
            + "Source C: 10.00\n" + shared + "Different CASE\nDifferent case\n";
        var strategy = new LineDeduplicationStrategy();

        var compressed = strategy.Compress(text);

        StringAssert.Contains(compressed, "Source A: 10.00");
        StringAssert.Contains(compressed, "Source B: 10.01");
        StringAssert.Contains(compressed, "Source C: 10.00");
        Assert.AreEqual(text, strategy.Decompress(compressed));
    }

    [TestMethod]
    public void RecompressionRemainsReversibleOneLayerAtATime()
    {
        var shared = new string('t', 240) + "\n";
        var text = "A\n" + shared + "B\n" + shared + "C\n" + shared;
        var strategy = new LineDeduplicationStrategy();
        var once = strategy.Compress(text);
        var twice = strategy.Compress(once);

        Assert.AreEqual(once, strategy.Decompress(twice));
        Assert.AreEqual(text, strategy.Decompress(strategy.Decompress(twice)));
    }

    [TestMethod]
    public void RejectsTruncatedAndUnknownReferencesInsteadOfReturningPartialText()
    {
        var strategy = new LineDeduplicationStrategy();
        var encoded = ReferencedTextFormat.Encode("[[ref:2]]", "[[ref:", ["Known text"]);

        Assert.ThrowsExactly<InvalidDataException>(() => strategy.Decompress(encoded));
        Assert.ThrowsExactly<InvalidDataException>(() => strategy.Decompress(encoded[..^1]));
        Assert.ThrowsExactly<InvalidDataException>(() => strategy.Decompress(ReferencedTextFormat.Magic));
    }

    [TestMethod]
    public void HonorsCancellationForCompressionAndDecompression()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var strategy = new LineDeduplicationStrategy();

        Assert.ThrowsExactly<OperationCanceledException>(() => strategy.Compress("Text", cancellation.Token));
        Assert.ThrowsExactly<OperationCanceledException>(() => strategy.Decompress("Text", cancellation.Token));
    }

    [TestMethod]
    public void RoundTripsDeterministicMixedContentWithOverlapsAndSmallDifferences()
    {
        var random = new Random(743);
        var strategy = new LineDeduplicationStrategy { MinimumMatchCharacters = 40 };
        var lines = Enumerable.Range(0, 12)
            .Select(index => "Line " + index + ": " + new string((char)('a' + index), 45) + (index % 2 == 0 ? "\r\n" : "\n"))
            .ToArray();
        for (var sample = 0; sample < 100; sample++)
        {
            var text = string.Concat(Enumerable.Range(0, random.Next(5, 65))
                .Select(index => lines[random.Next(lines.Length)]));

            Assert.AreEqual(text, strategy.Decompress(strategy.Compress(text)), "Round trip failed for sample " + sample);
        }
    }
}
