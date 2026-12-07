using System.Net;
using FlowBlox.AIAssistant.Models;
using FlowBlox.AIAssistant.Services;
using FlowBlox.AIAssistant.Tools;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Base;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBloxTest.Services;
using NSubstitute;

namespace FlowBloxTest.AIAssistant;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class ProviderTransportRetryTests
{
    private FlowBloxProject? _previousProject;

    [TestInitialize]
    public void Initialize()
    {
        _previousProject = FlowBloxProjectManager.Instance.ActiveProject;
        FlowBloxProjectManager.Instance.ActiveProject = new FlowBloxProject();
    }

    [TestCleanup]
    public void Cleanup() => FlowBloxProjectManager.Instance.ActiveProject = _previousProject;

    [TestMethod]
    public async Task InterruptedResponse_RetriesIdenticalRequestAndReturnsCompleteUsage()
    {
        var provider = new TransportFailureTestProvider
        {
            Name = "Fixture",
            FailuresRemaining = 2,
            Failure = new InvalidOperationException("SDK wrapper",
                new HttpRequestException("Sending failed",
                    new HttpIOException(HttpRequestError.ResponseEnded, "Synthetic premature response")))
        };
        var config = CreateConfiguration(provider);
        var request = CreateRequest();
        var retries = new List<int>();
        provider.TransportRetrying += (_, retry) => retries.Add(retry.RetryCount);

        var result = await new AiProviderExecutor().ExecuteChatAsync(request, config, CancellationToken.None);

        Assert.IsTrue(result.Success);
        Assert.AreEqual(3, provider.Attempts);
        CollectionAssert.AreEqual(new[] { 1, 2 }, retries);
        Assert.IsTrue(provider.Requests.All(sent => ReferenceEquals(request, sent)));
        Assert.AreEqual("Stable prefix", request.SystemMessages.Single().Content);
        Assert.AreEqual(100L, result.Usage.TotalInputTokens);
    }

    [TestMethod]
    public async Task RetryLimit_StopsAfterInitialAttemptAndThreeRetriesWithFullException()
    {
        var provider = new TransportFailureTestProvider
        {
            Name = "Fixture",
            FailuresRemaining = 10,
            Failure = new InvalidOperationException("SDK wrapper",
                new HttpRequestException(HttpRequestError.NameResolutionError, "Synthetic unknown host"))
        };
        var retries = new List<int>();
        provider.TransportRetrying += (_, retry) => retries.Add(retry.RetryCount);

        var result = await new AiProviderExecutor().ExecuteChatAsync(CreateRequest(), CreateConfiguration(provider), CancellationToken.None);

        Assert.IsFalse(result.Success);
        Assert.AreEqual(4, provider.Attempts);
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, retries);
        StringAssert.Contains(result.Error, "SDK wrapper");
        StringAssert.Contains(result.Error, "Synthetic unknown host");
        Assert.IsNull(result.Usage.TotalInputTokens);
    }

    [TestMethod]
    public async Task DisabledRetries_ReturnsFirstFailure()
    {
        var provider = new TransportFailureTestProvider { Name = "Fixture", FailuresRemaining = 1 };
        var config = CreateConfiguration(provider);
        config.TransportRetryCount = 0;

        var result = await new AiProviderExecutor().ExecuteChatAsync(CreateRequest(), config, CancellationToken.None);

        Assert.IsFalse(result.Success);
        Assert.AreEqual(1, provider.Attempts);
    }

    [TestMethod]
    public async Task AuthenticationFailure_IsNotRetried()
    {
        var provider = new TransportFailureTestProvider
        {
            Name = "Fixture",
            FailuresRemaining = 10,
            Failure = new HttpRequestException("Synthetic unauthorized response", null, HttpStatusCode.Unauthorized)
        };

        var result = await new AiProviderExecutor().ExecuteChatAsync(CreateRequest(), CreateConfiguration(provider), CancellationToken.None);

        Assert.IsFalse(result.Success);
        Assert.AreEqual(1, provider.Attempts);
    }

    [TestMethod]
    public async Task CancellationDuringRetryDelay_DoesNotSendAnotherRequest()
    {
        using var cancellation = new CancellationTokenSource();
        var provider = new TransportFailureTestProvider { Name = "Fixture", FailuresRemaining = 10 };
        provider.TransportRetrying += (_, _) => cancellation.Cancel();

        var result = await new AiProviderExecutor().ExecuteChatAsync(CreateRequest(), CreateConfiguration(provider), cancellation.Token);

        Assert.IsFalse(result.Success);
        Assert.AreEqual(1, provider.Attempts);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ProviderCancellation_IsReportedAsTimeout(bool taskCancellation)
    {
        var provider = new TransportFailureTestProvider
        {
            Name = "Fixture",
            FailuresRemaining = 1,
            Failure = taskCancellation
                ? new TaskCanceledException("Synthetic provider deadline")
                : new OperationCanceledException("Synthetic provider deadline")
        };

        var result = await new AiProviderExecutor().ExecuteChatAsync(CreateRequest(), CreateConfiguration(provider), CancellationToken.None);

        Assert.IsFalse(result.Success);
        Assert.AreEqual(1, provider.Attempts);
        StringAssert.Contains(result.Error, "timed out");
    }

    [TestMethod]
    public async Task CancellationDuringTransportAttempt_TakesPrecedenceOverNetworkFailure()
    {
        using var cancellation = new CancellationTokenSource();
        var provider = new TransportFailureTestProvider
        {
            Name = "Fixture",
            FailuresRemaining = 1,
            OnAttempt = cancellation.Cancel
        };
        var retries = 0;
        provider.TransportRetrying += (_, _) => retries++;

        var result = await new AiProviderExecutor().ExecuteChatAsync(CreateRequest(), CreateConfiguration(provider), cancellation.Token);

        Assert.IsFalse(result.Success);
        Assert.AreEqual(1, provider.Attempts);
        Assert.AreEqual(0, retries);
        StringAssert.Contains(result.Error, "cancelled");
    }

    [TestMethod]
    public async Task ProviderTimeout_CoversRetryBackoff()
    {
        var provider = new TransportFailureTestProvider { Name = "Fixture", FailuresRemaining = 10, TimeoutSeconds = 1 };

        var result = await new AiProviderExecutor().ExecuteChatAsync(CreateRequest(), CreateConfiguration(provider), CancellationToken.None);

        Assert.IsFalse(result.Success);
        Assert.IsLessThanOrEqualTo(2, provider.Attempts);
        StringAssert.Contains(result.Error, "timed out");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Assistant_EmitsRetryStatusAndDetachesHandlerAfterRun(bool exhaustRetries)
    {
        var provider = new TransportFailureTestProvider { Name = "Fixture", FailuresRemaining = exhaustRetries ? 4 : 1 };
        var config = CreateConfiguration(provider);
        var pricing = Substitute.For<IModelPricingCatalogueService>();
        pricing.GetPricingAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ModelPricing?>(null));
        var service = new AiAssistantService(new AiProviderExecutor(), new DefaultToolApi(),
            configurationProvider: () => config, pricingCatalogue: pricing);
        var lines = new List<AssistantTranscriptLine>();
        service.TranscriptLineAdded += (_, line) => lines.Add(line);
        try
        {
            var result = await service.ExecutePromptAsync("Respond without tools", CancellationToken.None);

            Assert.AreEqual(!exhaustRetries, result.Success);
            if (exhaustRetries)
            {
                Assert.HasCount(3, result.TranscriptLines.Where(line => line.Kind == AssistantTranscriptKind.Status && line.Text.StartsWith("Transport error.")));
                Assert.IsTrue(result.TranscriptLines.Any(line => line.Kind == AssistantTranscriptKind.Error && line.Text.Contains("System.Net.Http.HttpRequestException")));
            }
            Assert.HasCount(1, result.TranscriptLines.Where(line => line.Kind == AssistantTranscriptKind.Status && line.Text.Contains("Retrying (1/3)")));
            Assert.HasCount(1, lines.Where(line => line.Text.Contains("Retrying (1/3)")));
            var count = lines.Count;
            provider.FailuresRemaining = 1;
            await provider.ExecuteChatAsync(new AIChatRequest
            {
                Messages = { new AIChatMessage { Role = "user", Content = "Independent request" } },
                TransportRetryCount = 1
            }, CancellationToken.None);
            Assert.AreEqual(count, lines.Count);
        }
        finally
        {
            service.ResetSession();
        }
    }

    private static AssistantConfiguration CreateConfiguration(AIProviderBase provider)
    {
        var config = new AssistantConfiguration { EnableAutomaticAdjustment = false };
        config.Providers.Add(provider);
        return config;
    }

    private static AIChatRequest CreateRequest()
    {
        var request = new AIChatRequest();
        request.SystemMessages.Add(new AIChatMessage { Role = "system", Content = "Stable prefix" });
        request.Messages.Add(new AIChatMessage { Role = "user", Content = "Hello" });
        return request;
    }
}
