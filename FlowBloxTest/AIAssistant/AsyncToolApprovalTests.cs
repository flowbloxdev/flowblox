using FlowBlox.AIAssistant.Models;
using FlowBlox.AIAssistant.Tools;
using Newtonsoft.Json.Linq;

namespace FlowBloxTest.AIAssistant;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class AsyncToolApprovalTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task InputCommand_WaitsForAsyncDecisionBeforeAccessingHandler(bool approved)
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var decision = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var synchronousCallbackInvoked = false;
        var api = new DefaultToolApi
        {
            ToolExecutionConfirmationCallback = _ =>
            {
                synchronousCallbackInvoked = true;
                return true;
            },
            ToolExecutionConfirmationAsyncCallback = request =>
            {
                Assert.AreEqual("ExecuteInputFileCommand", request.ToolName);
                entered.SetResult();
                return decision.Task;
            }
        };

        var execution = api.ExecuteAsync(new ToolRequest
        {
            ToolName = "ExecuteInputFileCommand",
            Arguments = new JObject { ["key"] = "missing-synthetic-command" }
        }, CancellationToken.None);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.IsFalse(execution.IsCompleted);
        decision.SetResult(approved);
        var response = await execution.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.IsFalse(synchronousCallbackInvoked);
        Assert.IsFalse(response.Ok);
        Assert.AreEqual(!approved, response.Result?.Value<bool?>("cancelledByUser") == true);
    }
}
