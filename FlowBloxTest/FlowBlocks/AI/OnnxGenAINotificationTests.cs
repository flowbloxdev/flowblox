using FlowBlox.Core.Models.FlowBlocks.AI;

namespace FlowBloxTest.FlowBlocks.AI;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class OnnxGenAINotificationTests
{
    [TestMethod]
    [DataRow("DmlFusedNode_0_0: Exception(2) tid(83dc) 8007000E Für diesen Vorgang sind nicht genügend Speicherressourcen verfügbar.")]
    [DataRow("DirectML returned HRESULT 0x8007000e")]
    public void DirectMlOutOfMemoryUsesDedicatedNotification(string message)
    {
        Assert.AreEqual(OnnxRuntimeGenAiNotifications.InsufficientMemory,
            OnnxGenAIFlowBlock.GetNativeFailureNotification(message));
    }

    [TestMethod]
    [DataRow("max_length (262145) cannot be greater than model context_length (262144)")]
    [DataRow("input_ids size (5000) + current sequence length (0) exceeds max length (4096)")]
    [DataRow("Input tokens size (5000) exceeds the max length (4096)")]
    public void NativeContextLimitFailure_UsesDedicatedNotification(string message)
    {
        Assert.AreEqual(OnnxRuntimeGenAiNotifications.ContextWindowExceeded,
            OnnxGenAIFlowBlock.GetNativeFailureNotification(message));
    }

    [TestMethod]
    [DataRow("model context_length is 0 or was not set. It must be greater than 0")]
    [DataRow("search max_length is 0")]
    [DataRow("Failed to allocate memory for input tokens")]
    [DataRow("Unknown search option: max_length")]
    [DataRow("input_ids is empty")]
    public void OtherNativeFailure_RemainsExecutionFailed(string message)
    {
        Assert.AreEqual(OnnxRuntimeGenAiNotifications.ExecutionFailed,
            OnnxGenAIFlowBlock.GetNativeFailureNotification(message));
    }

}
