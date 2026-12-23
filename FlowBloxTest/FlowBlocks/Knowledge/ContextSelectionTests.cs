using FlowBlox.Core.Enums;
using FlowBlox.Core.Util.Knowledge.ContextSelection;

namespace FlowBloxTest.FlowBlocks.Knowledge;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class ContextSelectionTests
{
    [TestMethod]
    public void ReducerScoringUsesOneCompleteWindowUpToTheModelLimit()
    {
        var evaluated = new List<(int Offset, int Count)>();
        var score = ContextTokenWindows.ScorePassage(420, 470, true, (offset, count) =>
        {
            evaluated.Add((offset, count));
            return 0.4;
        }, default);

        Assert.AreEqual(0.4, score);
        CollectionAssert.AreEqual(new[] { (0, 420) }, evaluated);
    }

    [TestMethod]
    public void ReducerScoringOverlapsAndUsesTheHighestScoreWithoutLeavingGaps()
    {
        var evaluated = new List<(int Offset, int Count)>();
        var score = ContextTokenWindows.ScorePassage(990, 470, true, (offset, count) =>
        {
            evaluated.Add((offset, count));
            return offset == 353 ? 0.8 : 0.03;
        }, default);

        Assert.AreEqual(0.8, score);
        CollectionAssert.AreEqual(new[] { (0, 470), (353, 470), (706, 284) }, evaluated);
    }

    [TestMethod]
    public void PairedReducerScoringKeepsAnExcerptThatWouldNeedSeveralWindows()
    {
        var score = ContextTokenWindows.ScorePassage(471, 470, false,
            (_, _) => throw new InvalidOperationException("A paired comparison needs a complete excerpt."), default);

        Assert.IsNull(score);
    }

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
    public void NewlineTerminatedSeparatorRecognizesEitherLineEnding()
    {
        const string text = "--- SOURCE ---\r\nTitle A\r\nBody A\r\n--- SOURCE ---\nTitle B\nBody B";
        var sources = ContextSourceRanges.Split(text, "--- SOURCE ---\n", 1);

        Assert.HasCount(2, sources);
        Assert.AreEqual("Title A\r\n", text.Substring(sources[0].Start, sources[0].HeaderLength));
        Assert.AreEqual("Title B\n", text.Substring(sources[1].Start, sources[1].HeaderLength));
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
    public void SourceCoverageUsesDistinctSourcesBeforeAnotherWindowFromTheSameSource()
    {
        const string text = "alphabravo|deltaomega";
        ContextPassage[] passages =
        [
            new() { Start = 0, Length = 5, Score = 0.9 },
            new() { Start = 5, Length = 5, WindowIndex = 1, Score = 0.8 },
            new() { SourceStart = 11, Start = 11, Length = 5, Score = 0.7 },
            new() { SourceStart = 11, Start = 16, Length = 5, WindowIndex = 1, Score = 0.6 }
        ];

        var sourceCoverage = ContextPassageSelection.Select(text, 10, passages);
        var highestRelevance = ContextPassageSelection.Select(text, 10, passages, ContextSelectionStrategy.HighestRelevance);

        Assert.AreEqual("alpha" + Environment.NewLine + Environment.NewLine + "delta", sourceCoverage);
        Assert.AreEqual("alphabravo", highestRelevance);
    }

    [TestMethod]
    public void NeighborAwareCoverageKeepsAnAdjacentPassageBeforeUsingTheBudgetOnAnotherSource()
    {
        const string text = "one:detail|two|three|four|five";
        ContextPassage[] passages =
        [
            new() { Start = 0, Length = 4, Score = 0.9 },
            new() { Start = 4, Length = 6, WindowIndex = 1, Score = 0.85 },
            new() { SourceStart = 11, Start = 11, Length = 3, Score = 0.8 },
            new() { SourceStart = 15, Start = 15, Length = 5, Score = 0.7 },
            new() { SourceStart = 21, Start = 21, Length = 4, Score = 0.6 },
            new() { SourceStart = 26, Start = 26, Length = 4, Score = 0.45 }
        ];

        var sourceCoverage = ContextPassageSelection.Select(text, 20, passages);
        var withNeighbors = ContextPassageSelection.Select(text, 20, passages, ContextSelectionStrategy.SourceCoverageWithNeighbors);

        var separator = Environment.NewLine + Environment.NewLine;
        Assert.AreEqual(string.Join(separator, "one:", "two", "three", "four", "five"), sourceCoverage);
        Assert.AreEqual(string.Join(separator, "one:detail", "two", "three", "four"), withNeighbors);
    }

    [TestMethod]
    public void SourceCoverageFillsTheRemainingBudgetWithDirectNeighborsBeforeDistantWindows()
    {
        const string text = "best next far!|other";
        var result = ContextPassageSelection.Select(text, 14,
        [
            new() { Start = 0, Length = 5, Score = 0.9 },
            new() { Start = 5, Length = 5, WindowIndex = 1, Score = 0.1 },
            new() { Start = 10, Length = 4, WindowIndex = 2, Score = 0.8 },
            new() { SourceStart = 15, Start = 15, Length = 5, Score = 0.7 }
        ]);

        Assert.AreEqual("best next " + Environment.NewLine + Environment.NewLine + "other", result);
    }

    [TestMethod]
    public void SourceCoverageKeepsScoreOrderWhenOnlyOneSourceHasPassingWindows()
    {
        const string text = "best next far!";
        var result = ContextPassageSelection.Select(text, 9,
        [
            new() { Start = 0, Length = 5, Score = 0.9 },
            new() { Start = 5, Length = 5, WindowIndex = 1, Score = 0.1 },
            new() { Start = 10, Length = 4, WindowIndex = 2, Score = 0.8 }
        ]);

        Assert.AreEqual("best " + Environment.NewLine + Environment.NewLine + "far!", result);
    }

    [TestMethod]
    public void InvalidOffsetsCannotSilentlyReturnPartialEvidence()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => ContextPassageSelection.Select("source", 20,
            [new() { Start = 4, Length = 10, Score = 1 }]));
    }

}
