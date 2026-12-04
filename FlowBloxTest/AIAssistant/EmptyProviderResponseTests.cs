using FlowBlox.AIAssistant.Builder;
using FlowBlox.AIAssistant.Models;
using FlowBlox.AIAssistant.Services;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Base;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Providers;
using FlowBloxTest.FlowBlocks.Knowledge;
using FlowBloxTest.Services;
using Newtonsoft.Json.Linq;

namespace FlowBloxTest.AIAssistant;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class EmptyProviderResponseTests
{
    [TestMethod]
    [DataRow("OpenAI")]
    [DataRow("DeepSeek")]
    [DataRow("Kimi")]
    [DataRow("Mistral")]
    [DataRow("xAI")]
    public async Task ChatCompletions_RejectWhitespaceAndKeepStopReasonAndUsage(string providerType)
    {
        using var api = new KnowledgeHttpServer(_ => new KnowledgeHttpResponse
        {
            Body = """
                {"id":"fixture","object":"chat.completion","created":1,"model":"fixture",
                "choices":[{"index":0,"finish_reason":"length","message":{"role":"assistant","content":" \n "}}],
                "usage":{"prompt_tokens":100,"completion_tokens":20,"prompt_tokens_details":{"cached_tokens":0}}}
                """
        });
        AIProviderBase provider = providerType switch
        {
            "DeepSeek" => new DeepSeekAIProvider(),
            "Kimi" => new KimiAIProvider(),
            "Mistral" => new MistralAIProvider(),
            "xAI" => new XAIProvider(),
            _ => new OpenAIProvider()
        };
        provider.ApiKey = "fixture-key";
        provider.BaseUrl = api.BaseUrl;
        provider.DefaultModel = "fixture-model";
        var request = new AIChatRequest();
        request.Messages.Add(new AIChatMessage { Role = "user", Content = "Inspect project" });

        var response = await provider.ExecuteChatAsync(request, CancellationToken.None);

        Assert.IsFalse(response.Success);
        Assert.IsTrue(response.IsEmptyResponse);
        Assert.AreEqual("length", response.StopReason);
        StringAssert.Contains(response.Error, "length");
        Assert.AreEqual(100L, response.Usage.TotalInputTokens);
        Assert.AreEqual(20L, response.Usage.OutputTokens);
    }

    [TestMethod]
    public async Task EmptyWorkingResponse_AbortsOnceWithoutFormatCorrectionOrFakeAssistantHistory()
    {
        var executor = new QueuedAiExecutor(" \n ");
        var configuration = new AssistantConfiguration { EnableAutomaticAdjustment = false, AttachProjectJsonAutomatically = false };
        var service = new AiAssistantService(executor, new EmptyToolApi(), configurationProvider: () => configuration);
        try
        {
            var error = await Assert.ThrowsAsync<AIEmptyResponseException>(() => service.ExecutePromptAsync("Inspect project", CancellationToken.None));
            Assert.IsFalse(string.IsNullOrWhiteSpace(error.Message));
            Assert.AreEqual(1, executor.Requests.Count);
            Assert.AreEqual(1, service.SessionUsage.Requests);
            var history = new AiAssistantHistoryDocument();
            service.UpdateHistorySessionMetadata(history);
            Assert.IsFalse(history.SessionMessages.Any(message => message.Role == "assistant"));
            Assert.IsFalse(history.SessionMessages.OfType<AssistantMessagePair>().Any());
        }
        finally
        {
            service.ResetSession();
        }
    }
}
