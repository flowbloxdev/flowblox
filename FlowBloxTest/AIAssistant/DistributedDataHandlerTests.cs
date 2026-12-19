using FlowBlox.AIAssistant.Models;
using FlowBlox.AIAssistant.Tools;
using FlowBlox.Core.Util.DistributedData;
using Newtonsoft.Json.Linq;

namespace FlowBloxTest.AIAssistant;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class DistributedDataHandlerTests
{
    [TestMethod]
    [DataRow("skill_project")]
    [DataRow("example_project")]
    [DataRow("demo_prompts")]
    public async Task List_ReturnsFilesThatCanBeResolved(string dataType)
    {
        var response = await Execute("GetDistributedData", new JObject { ["dataType"] = dataType });

        Assert.IsTrue(response.Ok, response.Error);
        var files = response.Result["dataTypes"]!.Single()!["fileNames"]!.Values<string>().ToArray();
        Assert.IsNotEmpty(files);
        foreach (var file in files)
        {
            var path = DistributedDataCatalog.ResolvePath(dataType, file);
            Assert.IsTrue(File.Exists(path));
            Assert.IsTrue(DistributedDataCatalog.IsDistributedDataPath(path));
        }
    }

    [TestMethod]
    [DataRow("OnnxContextSelectionFlowBlock")]
    [DataRow("FlowBlox.Core.Models.FlowBlocks.AI.OnnxContextSelectionFlowBlock")]
    public async Task PythonList_ReturnsSetupCommandsFromTheOnnxCatalog(string componentType)
    {
        var response = await Execute("GetDistributedData", new JObject
        {
            ["dataType"] = "python",
            ["onnxComponentType"] = componentType
        });

        Assert.IsTrue(response.Ok, response.Error);
        var presets = response.Result["onnxPresets"]!.ToArray();
        Assert.HasCount(2, presets);
        var miniLm = presets.Single(preset =>
            preset.Value<string>("distributedScript") == "download_mmarco_minilmv2_onnx.py");
        StringAssert.Contains(miniLm.Value<string>("command")!, "--provider \"$Options::AI.Onnx.Provider\"");
        StringAssert.Contains(miniLm.Value<string>("command")!, "--model-directory-link");
    }

    [TestMethod]
    public async Task Read_ReturnsContentsOfRequestedFile()
    {
        const string fileName = "export_mdeberta_v3_base_squad2_onnx.py";
        var response = await Execute("GetDistributedDataContent", new JObject
        {
            ["dataType"] = "python",
            ["fileName"] = fileName
        });

        Assert.IsTrue(response.Ok, response.Error);
        Assert.AreEqual(
            File.ReadAllText(DistributedDataCatalog.ResolvePath("python", fileName)),
            response.Result.Value<string>("content"));
    }

    [TestMethod]
    [DataRow("../export_mdeberta_v3_base_squad2_onnx.py")]
    [DataRow("..\\export_mdeberta_v3_base_squad2_onnx.py")]
    public async Task Read_RejectsPathTraversal(string fileName)
    {
        var response = await Execute("GetDistributedDataContent", new JObject
        {
            ["dataType"] = "python",
            ["fileName"] = fileName
        });

        Assert.IsFalse(response.Ok);
    }

    [TestMethod]
    public async Task DemoPrompts_ListOnlyNeutralFiles()
    {
        var response = await Execute("GetDistributedData", new JObject { ["dataType"] = "demo_prompts" });
        Assert.IsTrue(response.Ok, response.Error);
        var files = response.Result["dataTypes"]!.Single()!["fileNames"]!.Values<string>().ToArray();
        Assert.IsFalse(files.Any(file => file.EndsWith(".de.txt", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public async Task DemoPrompts_AllowReadingLocalizedContent()
    {
        const string localizedFile = "filter-records-by-code.de.txt";
        var localized = await Execute("GetDistributedDataContent", new JObject
        {
            ["dataType"] = "demo_prompts",
            ["fileName"] = localizedFile
        });

        Assert.IsTrue(localized.Ok, localized.Error);
        Assert.AreEqual(
            File.ReadAllText(DistributedDataCatalog.ResolvePath("demo_prompts", localizedFile)),
            localized.Result.Value<string>("content"));
    }

    [TestMethod]
    public void UserProject_IsNotClassifiedAsDistributedData()
    {
        var path = Path.Combine(Path.GetTempPath(), "FlowBlox", "project.fbprj");
        Assert.IsFalse(DistributedDataCatalog.IsDistributedDataPath(path));
    }

    private static Task<ToolResponse> Execute(string toolName, JObject arguments) =>
        new DefaultToolApi().ExecuteAsync(new ToolRequest { ToolName = toolName, Arguments = arguments }, CancellationToken.None);
}
