using System.Net;
using FlowBlox.AIAssistant.Services;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Base;
using Newtonsoft.Json.Linq;

namespace FlowBloxTest.AIAssistant;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class ModelPricingCatalogueTests
{
    [TestMethod]
    public async Task Catalogue_SharesDownloadAcrossModelsAndReloadsPersistentEntryOffline()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            var handler = new CatalogueHandler();
            using var client = new HttpClient(handler);
            var service = new LiteLlmModelPricingCatalogueService(client, directory, () => TimeSpan.FromHours(72));
            var first = await service.GetPricingAsync("OpenAI", "sample", CancellationToken.None);
            var second = await service.GetPricingAsync("DeepSeek", "sample", CancellationToken.None);
            Assert.AreEqual(0.001m, first!.InputCostPerToken);
            Assert.AreEqual(0.002m, second!.InputCostPerToken);
            Assert.AreEqual(1, handler.Requests);
            Assert.IsNull(await service.GetPricingAsync("Anthropic", "sample", CancellationToken.None));
            Assert.AreEqual(1, handler.Requests);

            handler.Fail = true;
            var offline = new LiteLlmModelPricingCatalogueService(client, directory, () => TimeSpan.Zero);
            var cached = await offline.GetPricingAsync("DeepSeek", "sample", CancellationToken.None);
            Assert.AreEqual(second.InputCostPerToken, cached!.InputCostPerToken);
            await offline.GetPricingAsync("DeepSeek", "sample", CancellationToken.None);
            Assert.AreEqual(2, handler.Requests, "A failed refresh must back off instead of retrying for every completion.");
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, true);
        }
    }

    [TestMethod]
    public async Task Catalogue_UnknownModelAndUnavailableSourceReturnUnavailable()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        using var client = new HttpClient(new CatalogueHandler { Fail = true });
        var service = new LiteLlmModelPricingCatalogueService(client, directory, () => TimeSpan.FromHours(72));
        Assert.IsNull(await service.GetPricingAsync("Kimi", "unknown", CancellationToken.None));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Catalogue_SeparatesAlternativeTariffsFromUnsupportedStandardTiers(bool unsupportedStandardTier)
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            var catalogue = JObject.Parse("""
                {"sample":{"litellm_provider":"openai",
                "input_cost_per_token":0.001,"output_cost_per_token":0.002,"cache_read_input_token_cost":0.0001,
                "input_cost_per_token_above_272k_tokens":0.002,
                "output_cost_per_token_above_272k_tokens":0.003,
                "cache_read_input_token_cost_above_272k_tokens":0.0002,
                "input_cost_per_token_above_272k_tokens_batches":0.0005,
                "input_cost_per_token_above_272k_tokens_flex":0.0005,
                "input_cost_per_token_above_272k_tokens_priority":0.004,
                "output_cost_per_token_above_272k_tokens_ultrafast":0.009,
                "cache_creation_input_token_cost_above_12hr":0.005,
                "cache_creation_input_token_cost_above_12hr_above_272k_tokens":0.01,
                "max_requests_above_daily_quota":100}}
                """);
            if (unsupportedStandardTier)
                catalogue["sample"]!["input_cost_per_token_above_dynamic_tokens"] = 0.1m;
            using var client = new HttpClient(new CatalogueHandler { Catalogue = catalogue.ToString() });
            var service = new LiteLlmModelPricingCatalogueService(client, directory, () => TimeSpan.FromHours(72));
            var pricing = await service.GetPricingAsync("OpenAI", "sample", CancellationToken.None);
            var usage = new AIUsage
            {
                TotalInputTokens = 1000,
                UncachedInputTokens = 200,
                CachedInputTokens = 800,
                CacheWriteInputTokens = 0,
                OutputTokens = 50
            };
            var cost = AssistantCostCalculator.Calculate(usage, pricing);
            if (unsupportedStandardTier)
            {
                Assert.IsNull(cost, "An unknown standard tariff must still prevent invented cost estimates.");
                return;
            }
            Assert.IsNotNull(cost);
            Assert.AreEqual(0.38m, cost.Value.Cost);
            usage.TotalInputTokens = 300000;
            usage.UncachedInputTokens = 100000;
            usage.CachedInputTokens = 200000;
            Assert.AreEqual(240.15m, AssistantCostCalculator.Calculate(usage, pricing)!.Value.Cost);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, true);
        }
    }

    private sealed class CatalogueHandler : HttpMessageHandler
    {
        public int Requests { get; private set; }
        public bool Fail { get; set; }
        public string Catalogue { get; set; } = """
            {"sample":{"litellm_provider":"openai","input_cost_per_token":0.001},
            "deepseek/sample":{"litellm_provider":"deepseek","input_cost_per_token":0.002}}
            """;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            if (Fail)
                throw new HttpRequestException("Offline fixture");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(Catalogue)
            });
        }
    }
}
