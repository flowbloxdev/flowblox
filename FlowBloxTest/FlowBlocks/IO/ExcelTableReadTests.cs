using FlowBlox.Core.Models.Components.IO;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;
using OfficeOpenXml;

namespace FlowBloxTest.FlowBlocks.IO;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class ExcelTableReadTests
{
    private string _directory = null!;

    [TestInitialize]
    public void Initialize()
    {
        _directory = Path.Combine(Path.GetTempPath(), "flowblox-excel-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        ExcelPackage.License.SetNonCommercialPersonal("FlowBlox unit tests");
    }

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_directory, true);

    [TestMethod]
    public void DynamicWorksheetNameIsResolvedAgainAfterAnEarlierReadWithAnEmptyField()
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var sheetName = project.FlowBloxRegistry.CreateUserField(UserFieldTypes.Memory, FieldTypes.Text, "SheetName");
        sheetName.StringValue = string.Empty;
        var path = Path.Combine(_directory, "dynamic-sheets.xlsx");
        using (var package = new ExcelPackage())
        {
            var overview = package.Workbook.Worksheets.Add("Overview");
            overview.Cells[1, 1].Value = "Title";
            overview.Cells[2, 1].Value = "Overview data";
            var first = package.Workbook.Worksheets.Add("First (data)");
            first.Cells[1, 1].Value = "ItemCode";
            first.Cells[2, 1].Value = "A-01";
            var second = package.Workbook.Worksheets.Add("Second (data)");
            second.Cells[1, 1].Value = "ItemCode";
            second.Cells[2, 1].Value = "B-02";
            package.SaveAs(new FileInfo(path));
        }

        var table = new ExcelTable
        {
            DataSource = new FileObject { FilePath = path },
            WorksheetName = sheetName.FullyQualifiedName
        };

        Assert.AreEqual("Overview data", table.Read().Rows[0]["Title"]);

        sheetName.StringValue = "First (data)";
        Assert.AreEqual("A-01", table.Read().Rows[0]["ItemCode"]);

        sheetName.StringValue = "Second (data)";
        Assert.AreEqual("B-02", table.Read().Rows[0]["ItemCode"]);
        Assert.AreEqual(sheetName.FullyQualifiedName, table.WorksheetName);
    }

    [TestMethod]
    [DataRow("Url", true)]
    [DataRow("BaseUrl", true)]
    [DataRow("PageUrl", true)]
    [DataRow("URL", true)]
    [DataRow("Url", false)]
    public void UrlHyperlinksUseTheirTargetByDefaultAndCanKeepDisplayedText(string columnName, bool readTargets)
    {
        var path = Path.Combine(_directory, "hyperlinks.xlsx");
        using (var package = new ExcelPackage())
        {
            var sheet = package.Workbook.Worksheets.Add("Data");
            sheet.Cells[1, 1].Value = columnName;
            sheet.Cells[1, 2].Value = "Title";
            sheet.Cells[1, 3].Value = "Code";
            sheet.Cells[2, 1].Value = "The Everyday Table - Recipes to keep";
            sheet.Cells[2, 1].Hyperlink = new Uri("https://example.test/recipes/");
            sheet.Cells[2, 2].Value = "Recipe collection";
            sheet.Cells[2, 2].Hyperlink = new Uri("https://example.test/about/");
            sheet.Cells[2, 3].Value = 123;
            sheet.Cells[2, 3].Style.Numberformat.Format = "00000";
            sheet.Cells[3, 1].Value = "https://example.test/plain";
            package.SaveAs(new FileInfo(path));
        }

        var table = new ExcelTable
        {
            DataSource = new FileObject { FilePath = path },
            UseHeader = true
        };
        if (!readTargets)
            table.ReadHyperlinkTargets = false;

        var result = table.Read();

        Assert.AreEqual(readTargets ? "https://example.test/recipes/" : "The Everyday Table - Recipes to keep", result.Rows[0][columnName]);
        Assert.AreEqual("Recipe collection", result.Rows[0]["Title"]);
        Assert.AreEqual("00123", result.Rows[0]["Code"]);
        Assert.AreEqual("https://example.test/plain", result.Rows[1][columnName]);
    }

    [TestMethod]
    public void SparseHeadersPreserveLaterColumnValuesAndPositions()
    {
        var path = Path.Combine(_directory, "sparse.xlsx");
        using (var package = new ExcelPackage())
        {
            var sheet = package.Workbook.Worksheets.Add("Data");
            sheet.Cells[1, 1].Value = "First";
            sheet.Cells[1, 3].Value = "Third";
            sheet.Cells[2, 1].Value = "left";
            sheet.Cells[2, 3].Value = "middle";
            sheet.Cells[2, 6].Value = "right";
            package.SaveAs(new FileInfo(path));
        }
        var table = new ExcelTable { DataSource = new FileObject { FilePath = path }, UseHeader = true };
        var result = table.Read();
        Assert.AreEqual(6, result.Columns.Count);
        Assert.AreEqual("middle", result.Rows[0]["Third"]);
        Assert.AreEqual("right", result.Rows[0][5]);
        Assert.AreEqual(DBNull.Value, result.Rows[0][1]);
    }

    [TestMethod]
    public void DuplicateAndMissingHeadersRetainIndependentColumns()
    {
        var path = Path.Combine(_directory, "duplicates.xlsx");
        using (var package = new ExcelPackage())
        {
            var sheet = package.Workbook.Worksheets.Add("Data");
            sheet.Cells[1, 1].Value = "Name";
            sheet.Cells[1, 3].Value = "Name";
            sheet.Cells[1, 4].Value = "Column 2";
            for (var column = 1; column <= 4; column++)
                sheet.Cells[2, column].Value = "value-" + column;
            package.SaveAs(new FileInfo(path));
        }
        var table = new ExcelTable { DataSource = new FileObject { FilePath = path }, UseHeader = true };
        var result = table.Read();
        var names = result.Columns.Cast<System.Data.DataColumn>()
            .Select(column => column.ColumnName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        Assert.HasCount(4, names);
        CollectionAssert.AreEqual(new object[] { "value-1", "value-2", "value-3", "value-4" }, result.Rows[0].ItemArray);
    }

    [TestMethod]
    public void SparseRowsWithoutHeadersKeepLeadingAndIntermediateEmptyCells()
    {
        var path = Path.Combine(_directory, "no-headers.xlsx");
        using (var package = new ExcelPackage())
        {
            var sheet = package.Workbook.Worksheets.Add("Data");
            sheet.Cells[1, 3].Value = "first row";
            sheet.Cells[2, 5].Value = "second row";
            package.SaveAs(new FileInfo(path));
        }
        var table = new ExcelTable { DataSource = new FileObject { FilePath = path }, UseHeader = false };
        var result = table.Read();
        Assert.AreEqual(5, result.Columns.Count);
        Assert.AreEqual(2, result.Rows.Count);
        Assert.AreEqual("first row", result.Rows[0][2]);
        Assert.AreEqual("second row", result.Rows[1][4]);
    }
}
