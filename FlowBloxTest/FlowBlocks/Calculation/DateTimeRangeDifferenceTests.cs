using FlowBlox.Core.Models.FlowBlocks.Calculation;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Test.Runtime;

namespace FlowBloxTest.FlowBlocks.Calculation;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class DateTimeRangeDifferenceTests : FlowBloxTestsBase
{
    [TestMethod]
    public void ExpandingBothBoundariesReturnsTwoOrderedNonOverlappingRanges()
    {
        var ranges = DateTimeRangeDifferenceFlowBlock.Subtract(Day(1), Day(10), Day(3), Day(7));

        Assert.AreEqual(2, ranges.Count);
        Assert.AreEqual(Day(1), ranges[0].Start);
        Assert.AreEqual(Day(2), ranges[0].End);
        Assert.AreEqual(Day(8), ranges[1].Start);
        Assert.AreEqual(Day(10), ranges[1].End);
    }

    [TestMethod]
    [DataRow(3, 7)]
    [DataRow(4, 6)]
    [DataRow(3, 3)]
    public void CoveredTargetHasNoRemainingDays(int start, int end)
    {
        Assert.AreEqual(0, DateTimeRangeDifferenceFlowBlock.Subtract(Day(start), Day(end), Day(3), Day(7)).Count);
    }

    [TestMethod]
    [DataRow(1, 2)]
    [DataRow(8, 10)]
    public void DisjointRequestReturnsTheEntireTarget(int start, int end)
    {
        var range = DateTimeRangeDifferenceFlowBlock.Subtract(Day(start), Day(end), Day(3), Day(7)).Single();

        Assert.AreEqual(Day(start), range.Start);
        Assert.AreEqual(Day(end), range.End);
    }

    [TestMethod]
    public void InvalidPreviousBoundaryPairCannotBeTreatedAsCompletedCoverage()
    {
        Assert.ThrowsExactly<ArgumentException>(() => DateTimeRangeDifferenceFlowBlock.Subtract(Day(1), Day(10), Day(3), null));
        Assert.ThrowsExactly<ArgumentException>(() => DateTimeRangeDifferenceFlowBlock.Subtract(Day(10), Day(1), null, null));
    }

    [TestMethod]
    public void SingleProcessedDayIsSubtractedFromBothSides()
    {
        var ranges = DateTimeRangeDifferenceFlowBlock.Subtract(Day(1), Day(10), Day(3), Day(3));

        Assert.AreEqual(2, ranges.Count);
        Assert.AreEqual(Day(2), ranges[0].End);
        Assert.AreEqual(Day(4), ranges[1].Start);
    }

    [TestMethod]
    public void ExecuteEmitsPairedCalendarDatesForMissingDays()
    {
        var project = new FlowBloxProject();
        FlowBloxProjectManager.Instance.ActiveProject = project;
        var start = CreateFlowBlock<StartFlowBlock>();
        var block = CreateFlowBlock<DateTimeRangeDifferenceFlowBlock>(start);
        var referenceDate = Day(20);
        block.StartDate = referenceDate.AddDays(-10).AddHours(15);
        block.EndDate = referenceDate.AddDays(-1).AddHours(4);
        block.PreviousStartDate = referenceDate.AddDays(-8);
        block.PreviousEndDate = referenceDate.AddDays(-4);

        Assert.IsTrue(block.Execute(new FlowBloxUnitTestRuntime(project), null));

        var rows = block.GridElementResult.Results;
        Assert.AreEqual(2, rows.Count);
        Assert.AreEqual(2, rows[0].FieldValueMappings.Count);
        Assert.AreEqual(referenceDate.AddDays(-10).ToString("yyyy-MM-dd"), rows[0].FieldValueMappings[0].Value);
        Assert.AreEqual(referenceDate.AddDays(-9).ToString("yyyy-MM-dd"), rows[0].FieldValueMappings[1].Value);
        Assert.AreEqual(referenceDate.AddDays(-3).ToString("yyyy-MM-dd"), rows[1].FieldValueMappings[0].Value);
        Assert.AreEqual(referenceDate.AddDays(-1).ToString("yyyy-MM-dd"), rows[1].FieldValueMappings[1].Value);
    }

    [TestMethod]
    public void SharedBoundaryDayIsExcludedFromTheRemainder()
    {
        var range = DateTimeRangeDifferenceFlowBlock.Subtract(Day(1), Day(3), Day(3), Day(7)).Single();

        Assert.AreEqual(Day(1), range.Start);
        Assert.AreEqual(Day(2), range.End);
    }

    [TestMethod]
    public void RightExtensionStartsAfterThePreviousLastDay()
    {
        var range = DateTimeRangeDifferenceFlowBlock.Subtract(Day(1), Day(20), Day(1), Day(10)).Single();

        Assert.AreEqual(Day(11), range.Start);
        Assert.AreEqual(Day(20), range.End);
    }

    [TestMethod]
    public void WithoutAPreviousRangeTheEntireTargetRemains()
    {
        var range = DateTimeRangeDifferenceFlowBlock.Subtract(Day(1), Day(20), null, null).Single();

        Assert.AreEqual(Day(1), range.Start);
        Assert.AreEqual(Day(20), range.End);
    }

    [TestMethod]
    public void TimeOfDayDoesNotChangeAnInclusiveSingleDayRequest()
    {
        var range = DateTimeRangeDifferenceFlowBlock.Subtract(Day(3).AddHours(20), Day(3).AddHours(1), null, null).Single();

        Assert.AreEqual(Day(3), range.Start);
        Assert.AreEqual(Day(3), range.End);
    }

    private static DateTime Day(int day) => new(2026, 11, day);
}
