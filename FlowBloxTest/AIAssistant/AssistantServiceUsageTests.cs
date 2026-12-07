using FlowBlox.AIAssistant.Models;
using FlowBlox.AIAssistant.Services;
using FlowBlox.AIAssistant.Tools;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Base;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Providers;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;

namespace FlowBloxTest.AIAssistant;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class AssistantServiceUsageTests
{
    [TestMethod]
    [DataRow(2000L, true, 2000)]
    [DataRow(500L, true, 500)]
    [DataRow(0L, true, 1000)]
    [DataRow(0L, false, 1000)]
    public async Task ContextUsage_KeepsLastMeasurementUntilNewPositiveUsageArrives(
        long nextInputTokens,
        bool reportUsage,
        int expectedContextTokens)
    {
        var executor = new UsageExecutor();
        var service = CreateUsageService(executor);
        try
        {
            await service.ExecutePromptAsync("First", CancellationToken.None);
            Assert.AreEqual(1000, service.CurrentContextTokens);
            var displayedValues = new List<int>();
            service.DebugStateChanged += (_, _) => displayedValues.Add(service.CurrentContextTokens);
            executor.BeforeResponse = () => Assert.AreEqual(1000, service.CurrentContextTokens);
            executor.InputTokens = nextInputTokens;
            executor.ReportUsage = reportUsage;

            await service.ExecutePromptAsync("Continue", CancellationToken.None);

            Assert.AreEqual(expectedContextTokens, service.CurrentContextTokens);
            Assert.IsTrue(displayedValues.All(value => value == 1000 || value == expectedContextTokens));

            var history = new AiAssistantHistoryDocument();
            service.UpdateHistorySessionMetadata(history);
            service.RestoreSession(history);
            executor.BeforeResponse = () => Assert.AreEqual(expectedContextTokens, service.CurrentContextTokens);
            await service.ExecutePromptAsync("Restored", CancellationToken.None);

            service.ResetSession();
            Assert.AreEqual(0, service.CurrentContextTokens);
            executor.BeforeResponse = () => Assert.IsTrue(service.CurrentContextTokens > 0);
            await service.ExecutePromptAsync("Fresh", CancellationToken.None);
        }
        finally
        {
            service.ResetSession();
        }
    }

    [TestMethod]
    public async Task Usage_IncludesSummariesOnceAndResetPreservesHistoryAndContext()
    {
        FlowBloxProjectManager.Instance.ActiveProject = new FlowBloxProject();
        var configuration = new AssistantConfiguration
        {
            MaxLatestMessages = 2,
            MinLatestMessages = 2,
            SummaryCompactionRate = 1d,
            EnableAutomaticAdjustment = false
        };
        configuration.Providers.Add(new OpenAIProvider { Name = "Fixture", DefaultModel = "synthetic" });
        var executor = new UsageExecutor();
        var service = new AiAssistantService(executor, new DefaultToolApi(),
            configurationProvider: () => configuration, pricingCatalogue: new FixturePricing());
        try
        {
            await service.ExecutePromptAsync("First", CancellationToken.None);
            await service.ExecutePromptAsync("Second", CancellationToken.None);
            await service.ExecutePromptAsync("Third", CancellationToken.None);
            Assert.IsTrue(executor.SummaryRequests > 0);
            Assert.AreEqual(executor.Requests, service.SessionUsage.Requests);
            Assert.AreEqual(executor.Requests * 1000L, service.SessionUsage.TotalInputTokens);
            Assert.AreEqual(executor.Requests * 1.1m, service.SessionUsage.EstimatedCost);
            var context = service.CurrentContextTokens;
            var before = new AiAssistantHistoryDocument();
            service.UpdateHistorySessionMetadata(before);
            service.ResetSessionUsage();
            var after = new AiAssistantHistoryDocument();
            service.UpdateHistorySessionMetadata(after);
            Assert.AreEqual(0, after.Usage.Requests);
            Assert.AreEqual(before.SessionMessages.Count, after.SessionMessages.Count);
            Assert.AreEqual(before.ConversationSummary, after.ConversationSummary);
            Assert.AreEqual(context, service.CurrentContextTokens);
        }
        finally
        {
            service.ResetSession();
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ManualCancellation_ExcludesUnmeasuredRequestsButPreservesReportedUsage(bool reportUsage)
    {
        var executor = new UsageExecutor { CachedTokens = 800 };
        var service = CreateUsageService(executor);
        try
        {
            await service.ExecutePromptAsync("First", CancellationToken.None);
            var before = service.SessionUsage;
            using var cancellation = new CancellationTokenSource();
            executor.BeforeResponse = cancellation.Cancel;
            executor.Success = false;
            executor.ReportUsage = reportUsage;
            try
            {
                await service.ExecutePromptAsync("Cancelled", cancellation.Token);
                Assert.Fail("A manually cancelled response must propagate cancellation.");
            }
            catch (OperationCanceledException)
            {
            }

            var multiplier = reportUsage ? 2 : 1;
            var afterCancellation = service.SessionUsage;
            Assert.AreEqual(before.Requests * multiplier, afterCancellation.Requests);
            Assert.AreEqual(before.EstimatedCost * multiplier, afterCancellation.EstimatedCost);
            Assert.AreEqual(before.SavedByCaching * multiplier, afterCancellation.SavedByCaching);
            Assert.AreEqual(0, afterCancellation.UnpricedRequests);
            Assert.AreEqual(0, afterCancellation.IncompleteUsageRequests);

            executor.BeforeResponse = null;
            executor.Success = true;
            executor.ReportUsage = true;
            await service.ExecutePromptAsync("Continue", CancellationToken.None);
            var continued = service.SessionUsage;
            Assert.AreEqual(before.EstimatedCost * (multiplier + 1), continued.EstimatedCost);
            Assert.AreEqual(before.SavedByCaching * (multiplier + 1), continued.SavedByCaching);
            Assert.AreEqual(0, continued.UnpricedRequests);
            Assert.AreEqual(0, continued.IncompleteUsageRequests);

            var saved = new AiAssistantHistoryDocument();
            service.UpdateHistorySessionMetadata(saved);
            service.RestoreSession(saved);
            Assert.AreEqual(continued.EstimatedCost, service.SessionUsage.EstimatedCost);
            Assert.AreEqual(0, service.SessionUsage.IncompleteUsageRequests);
        }
        finally
        {
            service.ResetSession();
        }
    }

    [TestMethod]
    public async Task MissingUsageWithoutManualCancellation_RemainsIncomplete()
    {
        var executor = new UsageExecutor { Success = false, ReportUsage = false };
        var service = CreateUsageService(executor);
        try
        {
            await service.ExecutePromptAsync("Failed request", CancellationToken.None);
            Assert.AreEqual(1, service.SessionUsage.Requests);
            Assert.AreEqual(1, service.SessionUsage.UnpricedRequests);
            Assert.AreEqual(1, service.SessionUsage.IncompleteUsageRequests);
        }
        finally
        {
            service.ResetSession();
        }
    }

    private static AiAssistantService CreateUsageService(UsageExecutor executor)
    {
        FlowBloxProjectManager.Instance.ActiveProject = new FlowBloxProject();
        var configuration = new AssistantConfiguration { EnableAutomaticAdjustment = false };
        configuration.Providers.Add(new OpenAIProvider { Name = "Fixture", DefaultModel = "synthetic" });
        return new AiAssistantService(
            executor,
            new DefaultToolApi(),
            configurationProvider: () => configuration,
            pricingCatalogue: new FixturePricing());
    }

    private sealed class FixturePricing : IModelPricingCatalogueService
    {
        public Task<ModelPricing?> GetPricingAsync(string provider, string model, CancellationToken cancellationToken)
            => Task.FromResult<ModelPricing?>(new ModelPricing
            {
                InputCostPerToken = 0.001m,
                CacheReadCostPerToken = 0.0001m,
                OutputCostPerToken = 0.002m
            });
    }

    private sealed class UsageExecutor : IAiExecutor
    {
        public int Requests { get; private set; }
        public int SummaryRequests { get; private set; }
        public long CachedTokens { get; set; }
        public long InputTokens { get; set; } = 1000;
        public Action? BeforeResponse { get; set; }
        public bool Success { get; set; } = true;
        public bool ReportUsage { get; set; } = true;

        public Task<AiExecutorResult> ExecuteChatAsync(AIChatRequest request, AssistantConfiguration configuration, CancellationToken ct)
        {
            Requests++;
            var summary = request.Source == "FlowBloxAIAssistantSummary";
            if (summary)
                SummaryRequests++;
            BeforeResponse?.Invoke();
            return Task.FromResult(new AiExecutorResult
            {
                Success = Success,
                Error = Success ? string.Empty : "Synthetic request failure",
                OutputText = summary ? "Saved memory" : """{"assistantMessage":"Done","final":true,"toolCalls":[]}""",
                Usage = ReportUsage ? new AIUsage
                {
                    TotalInputTokens = InputTokens,
                    UncachedInputTokens = InputTokens - CachedTokens,
                    CachedInputTokens = CachedTokens,
                    CacheWriteInputTokens = 0,
                    OutputTokens = 50
                } : new AIUsage()
            });
        }
    }
}
