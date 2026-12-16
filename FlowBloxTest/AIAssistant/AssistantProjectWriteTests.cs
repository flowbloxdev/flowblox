using FlowBlox.AIAssistant.Models;
using FlowBlox.AIAssistant.Services;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBloxTest.Services;

namespace FlowBloxTest.AIAssistant;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class AssistantProjectWriteTests
{
    [TestMethod]
    [DataRow(true, false, true)]
    [DataRow(true, false, false)]
    [DataRow(true, true, false)]
    [DataRow(false, false, true)]
    public async Task RunCompletionReportsWritesOnceIncludingFailureAndCancellation(
        bool emitsWrites,
        bool cancels,
        bool succeeds)
    {
        var previousProject = FlowBloxProjectManager.Instance.ActiveProject;
        var project = new FlowBloxProject();
        FlowBloxProjectManager.Instance.ActiveProject = project;
        try
        {
            var tools = new ProjectWriteToolApi
            {
                EmitsWrites = emitsWrites,
                Cancels = cancels,
                Succeeds = succeeds
            };
            var executor = new QueuedAiExecutor(
                "{\"assistantMessage\":\"Apply edits.\",\"final\":false,\"toolCalls\":[{\"toolName\":\"WriteFixture\",\"arguments\":{}}]}",
                "{\"assistantMessage\":\"Done.\",\"final\":true,\"toolCalls\":[]}");
            var configuration = new AssistantConfiguration
            {
                MaxToolRounds = 2,
                EnableAutomaticAdjustment = false
            };
            var service = new AiAssistantService(executor, tools, configurationProvider: () => configuration);
            var completed = 0;
            service.ProjectWritesCompleted += (_, _) =>
            {
                completed++;
                project.State.CompleteExternalWriteBatch();
            };

            try
            {
                await service.ExecutePromptAsync("Apply synthetic edits.", CancellationToken.None);
                Assert.IsFalse(cancels, "The cancellation must propagate after reporting committed writes.");
            }
            catch (OperationCanceledException)
            {
                Assert.IsTrue(cancels);
            }

            Assert.AreEqual(emitsWrites ? 1 : 0, completed);
            Assert.AreEqual(emitsWrites ? 1L : 0L, project.State.ExternalWriteCount);
            Assert.AreEqual(0, tools.ObserverCount);
        }
        finally
        {
            FlowBloxProjectManager.Instance.ActiveProject = previousProject;
        }
    }
}
