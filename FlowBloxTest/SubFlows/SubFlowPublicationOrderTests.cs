using FlowBlox.Core.Util.Projects.SubFlows;

namespace FlowBloxTest.SubFlows;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class SubFlowPublicationOrderTests
{
    [TestMethod]
    public async Task Order_UsesDependenciesBeforeCallersEvenWhenTheSharedFlowAppearsAtTwoDepths()
    {
        var root = new SubFlowReference { DynamicName = "root" };
        var caller = new SubFlowReference { DynamicName = "caller" };
        var sharedWorkingFile = Path.Combine(Path.GetTempPath(), "shared.fbprj");
        var local = new SubFlowReference { FilePath = sharedWorkingFile };
        var remote = new SubFlowReference { ProjectGuid = Guid.NewGuid().ToString("N"), Endpoint = "https://flows.example.test/" };
        var builder = new SubFlowGraphBuilder(reference => Task.FromResult(new SubFlowProject
        {
            Reference = reference,
            LocalWorkingFile = reference == remote ? sharedWorkingFile : string.Empty,
            Children = reference == caller ? [remote] : []
        }));
        var graph = await builder.BuildAsync(new SubFlowProject { Reference = root, Children = [local, caller] }, 10, 5);
        var order = new SubFlowPublicationOrder(graph);

        var fullOrder = order.GetOrder([root.Key, caller.Key, sharedWorkingFile]);
        var withoutCaller = order.GetOrder([root.Key, sharedWorkingFile]);

        CollectionAssert.AreEqual(new[] { sharedWorkingFile, caller.Key, root.Key }, fullOrder!.ToArray());
        CollectionAssert.AreEqual(new[] { sharedWorkingFile, root.Key }, withoutCaller!.ToArray());
    }

    [TestMethod]
    public async Task Order_RejectsCyclesThatContainASelectedFlow()
    {
        var root = new SubFlowReference { DynamicName = "root" };
        var left = new SubFlowReference { DynamicName = "left" };
        var right = new SubFlowReference { DynamicName = "right" };
        var builder = new SubFlowGraphBuilder(reference => Task.FromResult(new SubFlowProject
        {
            Reference = reference,
            Children = reference == left ? [right] : [left]
        }));
        var graph = await builder.BuildAsync(new SubFlowProject { Reference = root, Children = [left] }, 10, 5);
        var order = new SubFlowPublicationOrder(graph);

        Assert.IsNull(order.GetOrder([root.Key, right.Key]));
        CollectionAssert.AreEqual(new[] { root.Key }, order.GetOrder([root.Key])!.ToArray());
    }
}
