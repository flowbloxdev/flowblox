using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;

namespace FlowBloxTest.FlowBlocks.Knowledge;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class OnnxContextSelectionFlowBlockTests : FlowBloxTestsBase
{
    [TestMethod]
    [DataRow(255)]
    [DataRow(256)]
    public void InputWithinBudgetDoesNotRequireAnInstalledModel(int length)
    {
        var project = new FlowBloxProject();
        FlowBloxProjectManager.Instance.ActiveProject = project;
        var start = CreateFlowBlock<StartFlowBlock>();
        var selection = CreateFlowBlock<OnnxContextSelectionFlowBlock>(start);
        selection.Prompt = "Find the relevant details.";
        selection.Context = new string('x', length);
        selection.TargetCharacters = 256;
        selection.ModelFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

        CreateRuntimeAndExecute(project);

        Assert.AreEqual(selection.Context, selection.ResultField.StringValue);
    }
}
