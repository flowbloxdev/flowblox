using System.Text;
using FlowBlox.Core.Exceptions;
using FlowBlox.Core.Util;

namespace FlowBloxTest.Util;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class CsvHeaderConversionTests
{
    [TestMethod]
    public void HeaderIndex_PreservesQuotedRecordsAndExistingMismatchedRowHandling()
    {
        const string csv = "Demo;metadata;extra\r\nItemCode;Description\r\nA-01;\"line one\r\nline two\"\r\nbroken\r\nB-02;done\r\n";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        var converter = new DataTableConverter(";", Encoding.UTF8);

        var result = converter.GetDataTableFromCsv(stream, hasHeader: true, headerIndex: 1);

        Assert.AreEqual(2, result.Columns.Count);
        Assert.AreEqual(2, result.Rows.Count);
        Assert.AreEqual("line one\r\nline two", result.Rows[0]["Description"]);
        Assert.AreEqual("B-02", result.Rows[1]["ItemCode"]);
    }

    [TestMethod]
    public void LeadingEmptyRows_WarnBeforeRejectingTheDefaultEmptyHeader()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("\r\n\r\nItemCode\r\nA-01\r\n"));
        var converter = new DataTableConverter(";", Encoding.UTF8);
        var counts = new List<int>();

        Assert.ThrowsExactly<TableHeaderException>(() => converter.GetDataTableFromCsv(
            stream,
            hasHeader: true,
            headerIndex: 0,
            counts.Add));

        CollectionAssert.AreEqual(new[] { 2 }, counts);
    }

    [TestMethod]
    public void EmptySelectedHeaderAfterContent_FailsWithoutALeadingEmptyRowsWarning()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("Demo title\r\n\r\nA-01\r\n"));
        var converter = new DataTableConverter(";", Encoding.UTF8);
        var counts = new List<int>();

        Assert.ThrowsExactly<TableHeaderException>(() => converter.GetDataTableFromCsv(
            stream,
            hasHeader: true,
            headerIndex: 1,
            counts.Add));

        Assert.IsEmpty(counts);
    }

    [TestMethod]
    public void DisabledHeader_IgnoresLeadingEmptyRowsAndDoesNotWarn()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("\r\n\r\nItemCode\r\nA-01\r\n"));
        var converter = new DataTableConverter(";", Encoding.UTF8);
        var counts = new List<int>();

        var result = converter.GetDataTableFromCsv(stream, hasHeader: false, headerIndex: 99, counts.Add);

        Assert.IsEmpty(counts);
        Assert.AreEqual("Column0", result.Columns[0].ColumnName);
        Assert.AreEqual(2, result.Rows.Count);
        Assert.AreEqual("ItemCode", result.Rows[0][0]);
    }
}
