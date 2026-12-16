using FlowBlox.Core.Models.Components.Text;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.FlowBlocks.TextOperations;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;

namespace FlowBloxTest.FlowBlocks.TextOperations;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class TextCompressionFlowBlockTests : FlowBloxTestsBase
{
    [TestMethod]
    public void BothPipesShareOneManagedStrategyAndRestoreTheInputInTheRuntime()
    {
        var project = new FlowBloxProject();
        FlowBloxProjectManager.Instance.ActiveProject = project;
        var start = CreateFlowBlock<StartFlowBlock>();
        var source = CreateUserField("Content");
        var shared = new string('s', 200) + "\n";
        source.StringValue = "Source A\n" + shared + "Source B\n" + shared + "Source C\n" + shared;
        var strategy = new LineDeduplicationStrategy { Name = "Shared strategy" };
        project.ManagedObjects.Add(strategy);
        var compress = CreateFlowBlock<TextCompressionFlowBlock>(start);
        compress.Strategy = strategy;
        compress.InputField = source;
        var decompress = CreateFlowBlock<TextDecompressionFlowBlock>(compress);
        decompress.Strategy = strategy;
        decompress.InputField = compress.ResultField;

        CreateRuntimeAndExecute(project);

        Assert.IsLessThan(source.StringValue.Length, compress.ResultField.StringValue.Length);
        Assert.AreEqual(source.StringValue, decompress.ResultField.StringValue);
    }
}
