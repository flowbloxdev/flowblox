using FlowBlox.Core.Models.FlowBlocks.AIRemote.Base;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Providers;
using FlowBloxTest.FlowBlocks.Knowledge;
using Newtonsoft.Json.Linq;

namespace FlowBloxTest.AIAssistant;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class AnthropicEmptyResponseTests
{
    [TestMethod]
    [DataRow("end_turn")]
    [DataRow("refusal")]
    [DataRow("max_tokens")]
    public async Task EmptyResponse_ReportsProviderStopReasonAndRetainsMeasuredUsage(string stopReason)
    {
        using var api = CreateServer(new JArray(), stopReason);
        var response = await ExecuteAsync(api);

        Assert.IsFalse(response.Success);
        Assert.IsTrue(response.IsEmptyResponse);
        Assert.AreEqual(stopReason, response.StopReason);
        StringAssert.Contains(response.Error, stopReason);
        Assert.AreEqual(100L, response.Usage.TotalInputTokens);
        Assert.AreEqual(2L, response.Usage.OutputTokens);
        Assert.AreEqual(1, api.Requests.Count);
    }

    [TestMethod]
    public async Task ThinkingWithoutAnswer_FailsWithoutExposingThinking()
    {
        using var api = CreateServer(new JArray(new JObject
        {
            ["type"] = "thinking",
            ["thinking"] = "Private fixture reasoning",
            ["signature"] = "fixture-signature"
        }), "end_turn");
        var response = await ExecuteAsync(api);

        Assert.IsFalse(response.Success);
        Assert.IsTrue(response.IsEmptyResponse);
        Assert.AreEqual("end_turn", response.StopReason);
        Assert.IsFalse(response.Error.Contains("Private fixture reasoning", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task MultipleTextBlocks_ReturnCompleteInstructionWithoutThinkingMetadata()
    {
        using var api = CreateServer(new JArray(
            new JObject { ["type"] = "text", ["text"] = "{\"assistantMessage\":\"Done\"," },
            new JObject { ["type"] = "text", ["text"] = "\"final\":true,\"toolCalls\":[]}" }), "end_turn");
        var response = await ExecuteAsync(api);

        Assert.IsTrue(response.Success, response.Error);
        Assert.IsTrue(JObject.Parse(response.Text).Value<bool>("final"));
        Assert.AreEqual("Done", JObject.Parse(response.Text).Value<string>("assistantMessage"));
    }

    private static KnowledgeHttpServer CreateServer(JArray content, string stopReason)
    {
        return new KnowledgeHttpServer(_ => new KnowledgeHttpResponse
        {
            Body = new JObject
            {
                ["id"] = "fixture-message",
                ["type"] = "message",
                ["role"] = "assistant",
                ["model"] = "fixture-model",
                ["stop_reason"] = stopReason,
                ["content"] = content,
                ["usage"] = new JObject { ["input_tokens"] = 100, ["output_tokens"] = 2 }
            }.ToString()
        });
    }

    private static Task<AIResponse> ExecuteAsync(KnowledgeHttpServer api)
    {
        var provider = new AnthropicAIProvider
        {
            ApiKey = "fixture-key",
            BaseUrl = api.BaseUrl,
            DefaultModel = "claude-fixture"
        };
        var request = new AIChatRequest { MaxTokens = 32768 };
        request.Messages.Add(new AIChatMessage { Role = "user", Content = "Inspect the fixture project" });
        return provider.ExecuteChatAsync(request, CancellationToken.None);
    }
}
