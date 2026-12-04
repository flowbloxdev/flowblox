using FlowBlox.AIAssistant.Builder;
using FlowBlox.AIAssistant.Models;
using FlowBlox.AIAssistant.Services;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Base;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Enums;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Providers;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBloxTest.Services;
using NSubstitute;

namespace FlowBloxTest.AIAssistant;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class AssistantOutputBudgetTests
{
    [TestMethod]
    [DataRow(0, 24000)]
    [DataRow(8192, 8192)]
    public async Task SummaryCompactionAndWorkingRequests_ShareOutputLimitAndKeepContextReserveLocal(int modelOutputLimit, int expectedOutputLimit)
    {
        FlowBloxProjectManager.Instance.ActiveProject = new FlowBloxProject();
        var configuration = new AssistantConfiguration
        {
            MaxContextTokens = 200000,
            ReservedResponseTokens = 4096,
            MaxOutputTokens = 24000,
            MaxLatestMessages = 1,
            MinLatestMessages = 1,
            MaxSummaryTokens = 10,
            EnableAutomaticAdjustment = false,
            AttachProjectJsonAutomatically = false
        };
        var executor = new ToolResultCompactionExecutor
        {
            SummaryResponse = _ => new AiExecutorResult { Success = true, OutputText = new string('s', 200) },
            CompactionResponse = _ => new AiExecutorResult { Success = true, OutputText = "Memory" }
        };
        configuration.Providers.Add(new RecordingOpenAICompatibleProvider { Name = "Fixture" });
        configuration.SelectedProviderName = "Fixture";
        var catalogue = Substitute.For<IModelPricingCatalogueService>();
        catalogue.GetPricingAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ModelPricing?>(new ModelPricing { MaxOutputTokens = modelOutputLimit > 0 ? modelOutputLimit : null }));
        var service = new AiAssistantService(executor, new EmptyToolApi(), configurationProvider: () => configuration, pricingCatalogue: catalogue);
        service.RestoreSession(new AiAssistantHistoryDocument
        {
            SessionMessages =
            [
                new AssistantSingleMessage { MessageRole = "user", Message = "Old task" },
                new AssistantSingleMessage { MessageRole = "assistant", Message = "Old result" },
                new AssistantSingleMessage { MessageRole = "user", Message = "Recent context" }
            ]
        });
        try
        {
            var result = await service.ExecutePromptAsync("Continue", CancellationToken.None);
            Assert.IsTrue(result.Success, string.Join("; ", result.Errors));
            CollectionAssert.AreEquivalent(
                new[] { string.Empty, "FlowBloxAIAssistantSummary", "FlowBloxAIAssistantCompaction" },
                executor.Requests.Select(request => request.Source).Distinct().ToArray());
            Assert.IsTrue(executor.Requests.All(request => request.MaxTokens == expectedOutputLimit));
            foreach (var request in executor.Requests)
                Assert.AreEqual(expectedOutputLimit, AnthropicAIProvider.BuildMessageParameters(request, "claude-fixture").MaxTokens);
            Assert.AreEqual(195904, service.EffectiveContextLimit);
        }
        finally
        {
            service.ResetSession();
        }
    }

    [TestMethod]
    [DataRow("FlowBloxAIAssistant")]
    [DataRow("FlowBloxAIAssistantSummary")]
    [DataRow("FlowBloxAIAssistantCompaction")]
    public async Task ProviderExecution_UsesConfiguredOutputLimitAndPreservesConfiguredReasoning(string source)
    {
        FlowBloxProjectManager.Instance.ActiveProject = new FlowBloxProject();
        var provider = new RecordingOpenAICompatibleProvider { Name = "Fixture", ReasoningEffort = AIReasoningEffort.High };
        var configuration = new AssistantConfiguration { ReservedResponseTokens = 4096, MaxOutputTokens = 12000 };
        configuration.Providers.Add(provider);
        configuration.SelectedProviderName = provider.Name;
        var request = new AIChatRequest { Source = source };
        request.Messages.Add(new AIChatMessage { Role = "user", Content = "Summarize the supplied context" });

        var result = await new AiProviderExecutor().ExecuteChatAsync(request, configuration, CancellationToken.None);

        Assert.IsTrue(result.Success, result.Error);
        var settings = provider.ExecutionSettings.Single();
        Assert.AreEqual(12000, settings.MaxTokens);
        Assert.AreEqual("high", settings.ReasoningEffort);
        Assert.AreEqual(AIReasoningEffort.High, provider.ReasoningEffort);
    }
}
