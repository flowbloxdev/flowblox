using FlowBlox.Core.Util.Knowledge;

namespace FlowBloxTest.FlowBlocks.Knowledge;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class ContextSelectionTests
{
    [TestMethod]
    public void SourceWindowsKeepTheirOwnHeadersAcrossMixedLineEndings()
    {
        const string text = "--- SOURCE ---Title A\r\nSource: A\r\nBody A\n--- SOURCE ---Title B\nSource: B\nBody B";

        var ranges = ContextSourceRanges.Split(text, "--- SOURCE ---", 2);

        Assert.HasCount(2, ranges);
        Assert.AreEqual("Title A\r\nSource: A\r\n", text.Substring(ranges[0].Start, ranges[0].HeaderLength));
        Assert.AreEqual("Title B\nSource: B\n", text.Substring(ranges[1].Start, ranges[1].HeaderLength));
        Assert.IsFalse(text.Substring(ranges[0].Start, ranges[0].Length).Contains("Body B", StringComparison.Ordinal));
    }

    [TestMethod]
    public void SharedSourceHeaderCountsOnceTowardsBudgetAndRemainsAttachedToSelectedContext()
    {
        const string text = "HEAD\nabcdefghi unrelated";
        var result = ContextPassageSelection.Select(text, 13,
        [
            new() { Start = 5, Length = 6, HeaderStart = 0, HeaderLength = 5, Score = 3 },
            new() { Start = 8, Length = 6, HeaderStart = 0, HeaderLength = 5, Score = 2 },
            new() { Start = 15, Length = 9, Score = 1 }
        ]);

        Assert.AreEqual("HEAD\nabcdefghi", result);
    }

    [TestMethod]
    public void HeaderOnlyAndUnmarkedSourcesRemainAvailableWithoutInventingBoundaries()
    {
        const string text = "Title\rReference\n";
        var sources = ContextSourceRanges.Split(text, null, 3);

        Assert.HasCount(1, sources);
        Assert.AreEqual(text.Length, sources[0].HeaderLength);
        Assert.AreEqual(text.Length, sources[0].Length);
    }

    [TestMethod]
    public void OverlappingSelectionsAreMergedWithoutDuplicatingTextOrUsingTheirBudgetTwice()
    {
        const string text = "abcdefghijklmnopqrstuv";
        var result = ContextPassageSelection.Select(text, 16,
        [
            new() { Start = 0, Length = 8, Score = 3 },
            new() { Start = 4, Length = 8, Score = 2 },
            new() { Start = 10, Length = 8, Score = 1 }
        ]);

        Assert.AreEqual("abcdefghijklmnopqr", result);
    }

    [TestMethod]
    public void RankedPassagesAreEmittedInSourceOrderAndGapsStaySeparated()
    {
        const string text = "first | omitted | last";
        var result = ContextPassageSelection.Select(text, 8,
        [
            new() { Start = 18, Length = 4, Score = 9 },
            new() { Start = 0, Length = 5, Score = 8 },
            new() { Start = 8, Length = 7, Score = 1 }
        ]);

        Assert.AreEqual("first" + Environment.NewLine + Environment.NewLine + "last", result);
    }

    [TestMethod]
    public void InvalidOffsetsCannotSilentlyReturnPartialEvidence()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => ContextPassageSelection.Select("source", 20,
            [new() { Start = 4, Length = 10, Score = 1 }]));
    }

}
