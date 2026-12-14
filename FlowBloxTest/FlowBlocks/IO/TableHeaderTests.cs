using System.Text;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components.IO;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Provider;
using OfficeOpenXml;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Util.Json;

namespace FlowBloxTest.FlowBlocks.IO;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class TableHeaderTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Read_SelectedHeaderSkipsLeadingRowsAndPreservesData(bool excel)
    {
        var table = CreateTable(excel,
            new[] { "Demo document" },
            Array.Empty<string>(),
            new[] { "ItemCode", "Title" },
            new[] { "A-01", "Demo item" });
        table.HeaderIndex = 2;

        var result = table.Read();

        Assert.AreEqual(2, result.Columns.Count);
        Assert.AreEqual(1, result.Rows.Count);
        Assert.AreEqual("A-01", result.Rows[0]["ItemCode"]);
        Assert.AreEqual("Demo item", result.Rows[0]["Title"]);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    [DataRow(false, true)]
    [DataRow(true, true)]
    public void Read_EmptyHeaderReportsTheTableAndSelectedIndexBeforeThrowing(bool excel, bool whitespace = false)
    {
        var table = CreateTable(excel,
            whitespace ? new[] { " ", "\t" } : Array.Empty<string>(),
            new[] { "ItemCode", "Title" },
            new[] { "A-01", "Demo item" });
        table.Name = "DemoTable";
        var project = CreateRuntimeProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var runtime = new TransientRuntime(project);
        var errors = new List<string>();
        runtime.LogMessageCreated += (_, message, level) =>
        {
            if (level == FlowBloxLogLevel.Error)
                errors.Add(message);
        };
        Assert.IsTrue(table.CanRead(runtime));

        var exception = Assert.ThrowsExactly<InvalidOperationException>(() => table.Read());

        Assert.HasCount(1, errors);
        StringAssert.Contains(errors[0], "DemoTable");
        StringAssert.Contains(errors[0], "HeaderIndex=0");
        Assert.AreEqual(errors[0], exception.Message);
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void Read_LeadingEmptyRowsWarnOnlyWhenHeadersAreEnabled(bool excel, bool useHeader)
    {
        var table = CreateTable(excel,
            Array.Empty<string>(),
            Array.Empty<string>(),
            new[] { "ItemCode" },
            new[] { "A-01" });
        table.Name = "DemoTable";
        table.UseHeader = useHeader;
        table.HeaderIndex = 2;
        var project = CreateRuntimeProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var runtime = new TransientRuntime(project);
        var warnings = new List<string>();
        runtime.LogMessageCreated += (_, message, level) =>
        {
            if (level == FlowBloxLogLevel.Warning)
                warnings.Add(message);
        };
        Assert.IsTrue(table.CanRead(runtime));

        var result = table.Read();

        Assert.AreEqual(useHeader ? 1 : 0, warnings.Count);
        if (useHeader)
        {
            StringAssert.Contains(warnings[0], "DemoTable");
            StringAssert.Contains(warnings[0], "2 empty row(s)");
            Assert.AreEqual("A-01", result.Rows[0]["ItemCode"]);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Read_HeaderBeyondAvailableRowsFailsAtTheTable(bool excel)
    {
        var table = CreateTable(excel, new[] { "ItemCode" });
        table.HeaderIndex = 3;

        var exception = Assert.ThrowsExactly<InvalidOperationException>(() => table.Read());

        StringAssert.Contains(exception.Message, "HeaderIndex=3");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Read_DisabledHeadersIgnoreHeaderIndexAndKeepTheFirstRow(bool excel)
    {
        var table = CreateTable(excel, new[] { "ItemCode" }, new[] { "A-01" });
        table.UseHeader = false;
        table.HeaderIndex = 99;

        var result = table.Read();

        Assert.AreEqual(excel ? "Column 1" : "Column0", result.Columns[0].ColumnName);
        Assert.AreEqual(2, result.Rows.Count);
        Assert.AreEqual("ItemCode", result.Rows[0][0]);
        Assert.AreEqual("A-01", result.Rows[1][0]);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Read_ResolvesHeaderIndexFromItsCurrentFieldValue(bool excel)
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var index = project.FlowBloxRegistry.CreateUserField(UserFieldTypes.Memory, FieldTypes.Integer, "DemoHeaderIndex");
        index.StringValue = "1";
        var table = CreateTable(excel,
            new[] { "Overview" },
            new[] { "ItemCode" },
            new[] { "OtherCode" },
            new[] { "A-01" });
        table.SetPropertySelectedField(nameof(table.HeaderIndex), index);

        var firstResult = table.Read();
        Assert.AreEqual("ItemCode", firstResult.Columns[0].ColumnName);
        Assert.AreEqual(2, firstResult.Rows.Count);

        index.StringValue = "2";
        var secondResult = table.Read();
        Assert.AreEqual("OtherCode", secondResult.Columns[0].ColumnName);
        Assert.AreEqual(1, secondResult.Rows.Count);
        Assert.AreEqual("A-01", secondResult.Rows[0][0]);
        Assert.AreEqual(0, table.HeaderIndex);
    }

    [TestMethod]
    public void ExcelHyperlinksUseTheSelectedHeaderRow()
    {
        ExcelPackage.License.SetNonCommercialPersonal("FlowBlox unit tests");
        using var package = new ExcelPackage();
        var sheet = package.Workbook.Worksheets.Add("Demo");
        sheet.Cells[2, 1].Value = "PageUrl";
        sheet.Cells[3, 1].Value = "Demo page";
        sheet.Cells[3, 1].Hyperlink = new Uri("https://example.test/demo");
        var table = new ExcelTable
        {
            DataSource = new HeaderTestDataObject { Content = package.GetAsByteArray() },
            HeaderIndex = 1
        };

        var result = table.Read();

        Assert.AreEqual("https://example.test/demo", result.Rows[0]["PageUrl"]);
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void LegacyHeaderFlagRetainsReadBehaviorAndExportsAsUseHeader(bool excel, bool legacyHeader)
    {
        var table = CreateTable(excel, new[] { "ItemCode" }, new[] { "A-01" });
        JsonConvert.PopulateObject(
            "{\"FirstRowHeader\":" + legacyHeader.ToString().ToLowerInvariant() + "}",
            table,
            JsonSettings.ProjectImport(new()));

        var result = table.Read();
        var exported = JObject.Parse(JsonConvert.SerializeObject(table, JsonSettings.ProjectExport()));

        Assert.AreEqual(legacyHeader ? 1 : 2, result.Rows.Count);
        Assert.AreEqual(legacyHeader ? "ItemCode" : excel ? "Column 1" : "Column0", result.Columns[0].ColumnName);
        Assert.AreEqual(legacyHeader, exported.Value<bool>(nameof(table.UseHeader)));
        Assert.IsNull(exported["FirstRowHeader"]);
        Assert.AreEqual(0, table.HeaderIndex);
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(true, true)]
    public void LegacyHeaderFieldSelectionMigratesAndStillTracksFieldValues(bool excel, bool companionProperty)
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var flag = project.FlowBloxRegistry.CreateUserField(UserFieldTypes.Memory, FieldTypes.Boolean, "DemoHeaderFlag");
        flag.StringValue = "false";
        var table = CreateTable(excel, new[] { "ItemCode" }, new[] { "A-01" });
        var legacy = new JObject
        {
            ["FirstRowHeader"] = true
        };
        if (companionProperty)
        {
            legacy["FirstRowHeader_SelectedField"] = JToken.FromObject(flag, JsonSerializer.Create(JsonSettings.ProjectExport()));
        }
        else
        {
            legacy["PropertySelectedFieldMap"] = new JObject { ["FirstRowHeader"] = flag.FullyQualifiedName };
        }
        JsonConvert.PopulateObject(legacy.ToString(), table, JsonSettings.ProjectImport(new()));

        Assert.AreEqual(2, table.Read().Rows.Count);
        flag.StringValue = "true";
        Assert.AreEqual(1, table.Read().Rows.Count);
        Assert.AreEqual(flag.FullyQualifiedName, table.GetPropertySelectedFieldName(nameof(table.UseHeader)));
        Assert.IsNull(table.GetPropertySelectedFieldName("FirstRowHeader"));
    }

    private static FlowBloxProject CreateRuntimeProject()
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var registry = project.FlowBloxRegistry;
        var start = registry.CreateFlowBlockUnregistered<StartFlowBlock>();
        registry.PostProcessFlowBlockCreated(start);
        registry.RegisterFlowBlock(start);
        return project;
    }

    private static DataTableBase CreateTable(bool excel, params string[][] rows)
    {
        var source = new HeaderTestDataObject { Name = "DemoSource" };
        if (!excel)
        {
            var text = string.Join("\r\n", rows.Select(row => string.Join(";", row))) + "\r\n";
            source.Content = Encoding.UTF8.GetBytes(text);
            return new CsvTable
            {
                DataSource = source,
                Separator = ";",
                EncodingName = DotNetEncodingNames.UTF8
            };
        }

        ExcelPackage.License.SetNonCommercialPersonal("FlowBlox unit tests");
        using var package = new ExcelPackage();
        var sheet = package.Workbook.Worksheets.Add("Demo");
        for (var row = 0; row < rows.Length; row++)
        {
            for (var column = 0; column < rows[row].Length; column++)
                sheet.Cells[row + 1, column + 1].Value = rows[row][column];
        }

        source.Content = package.GetAsByteArray();
        return new ExcelTable { DataSource = source };
    }
}
