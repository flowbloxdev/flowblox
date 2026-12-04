using FlowBlox.AIAssistant.Builder;
using FlowBlox.AIAssistant.Models;
using FlowBlox.AIAssistant.Services;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Base;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Providers;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBloxTest.FlowBlocks.Knowledge;
using FlowBloxTest.Services;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NSubstitute;

namespace FlowBloxTest.AIAssistant;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class ProviderReasoningHistoryTests
{
    private const string ToolReply = """{"assistantMessage":"Read project","final":false,"toolCalls":[{"toolName":"GetProjectJson","arguments":{}}]}""";
    private const string FinalReply = """{"assistantMessage":"Done","final":true,"toolCalls":[]}""";

    [TestMethod]
    [DataRow("DeepSeek")]
    [DataRow("Kimi")]
    public async Task ToolRoundsAndRestoredHistory_ReturnReasoningWithoutChangingTheSentPrefix(string providerType)
    {
        var replies = new Queue<string>([ToolReply, ToolReply, FinalReply, FinalReply]);
        var count = 0;
        using var api = new KnowledgeHttpServer(request =>
        {
            var messages = (JArray)request.Json["messages"]!;
            if (messages.OfType<JObject>().Any(message =>
                (string?)message["role"] == "assistant" && message["reasoning_content"]?.Type != JTokenType.String))
                return new KnowledgeHttpResponse { Status = 400, Body = "{\"error\":{\"message\":\"reasoning_content is required\",\"type\":\"invalid_request_error\"}}" };
            return Reply(replies.Dequeue(), $"Fixture reasoning {++count}");
        });
        FlowBloxProjectManager.Instance.ActiveProject = new FlowBloxProject();
        var provider = CreateProvider(api, providerType);
        var configuration = new AssistantConfiguration
        {
            EnableAutomaticAdjustment = false,
            AttachProjectJsonAutomatically = false,
            MaxContextTokens = 128000
        };
        configuration.Providers.Add(provider);
        configuration.SelectedProviderName = provider.Name;
        var catalogue = Substitute.For<IModelPricingCatalogueService>();
        catalogue.GetPricingAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ModelPricing?>(null));
        var service = new AiAssistantService(new AiProviderExecutor(), new EmptyToolApi(),
            configurationProvider: () => configuration, pricingCatalogue: catalogue);
        try
        {
            var result = await service.ExecutePromptAsync("Inspect this project", CancellationToken.None);
            Assert.IsTrue(result.Success, string.Join("; ", result.Errors));
            Assert.AreEqual(3, api.Requests.Count);
            var secondMessages = (JArray)api.Requests[1].Json["messages"]!;
            var thirdMessages = (JArray)api.Requests[2].Json["messages"]!;
            Assert.AreEqual("tool", (string?)secondMessages.Last!["role"]);
            Assert.AreEqual("Fixture reasoning 1", (string?)secondMessages.OfType<JObject>()
                .Single(message => (string?)message["role"] == "assistant")["reasoning_content"]);
            Assert.IsTrue(JToken.DeepEquals(secondMessages, new JArray(thirdMessages.Take(secondMessages.Count))));

            var saved = new AiAssistantHistoryDocument();
            service.UpdateHistorySessionMetadata(saved);
            var restored = JsonConvert.DeserializeObject<AiAssistantHistoryDocument>(JsonConvert.SerializeObject(saved))!;
            service.RestoreSession(restored);
            var continued = await service.ExecutePromptAsync("Continue", CancellationToken.None);
            Assert.IsTrue(continued.Success, string.Join("; ", continued.Errors));
            CollectionAssert.AreEqual(new[] { "Fixture reasoning 1", "Fixture reasoning 2", "Fixture reasoning 3" },
                ((JArray)api.Requests[3].Json["messages"]!).OfType<JObject>()
                    .Where(message => (string?)message["role"] == "assistant")
                    .Select(message => (string)message["reasoning_content"]!).ToArray());
        }
        finally
        {
            service.ResetSession();
        }
    }

    [TestMethod]
    [DataRow("DeepSeek")]
    [DataRow("Kimi")]
    public async Task MaintenanceContinuation_PreservesToolAndSummaryReasoning(string providerType)
    {
        var count = 0;
        using var api = new KnowledgeHttpServer(_ => Reply(ToolReply, $"Fixture reasoning {++count}"));
        var provider = CreateProvider(api, providerType);
        var initial = new AIChatRequest();
        initial.Messages.Add(new AIChatMessage { Role = "user", Content = "Read project" });
        var first = await provider.ExecuteChatAsync(initial, CancellationToken.None);
        Assert.IsTrue(first.Success, first.Error);
        var prefix = AssistantChatRequestBuilder.Build("System", "Bootstrap", string.Empty,
            [new AssistantMessagePair { AssistantRequest = ToolReply, ToolApiResponse = "{\"ok\":true}", Metadata = first.MessageMetadata }],
            string.Empty, 40, 2, provider,
            new AssistantTokenBudget { MaxContextTokens = 128000, ApproximateCharactersPerToken = 4 }).Request;
        var summary = await provider.ExecuteChatAsync(prefix, CancellationToken.None);
        Assert.IsTrue(summary.Success, summary.Error);
        var branch = AssistantMaintenanceRequestBuilder.Continue(prefix, "Summary", summary.MessageMetadata, provider);
        var operation = new AIChatRequest();
        operation.Messages.Add(new AIChatMessage { Role = "user", Content = "Compact the summary" });
        var response = await provider.ExecuteChatAsync(AssistantMaintenanceRequestBuilder.Append(branch, operation), CancellationToken.None);
        Assert.IsTrue(response.Success, response.Error);
        CollectionAssert.AreEqual(new[] { "Fixture reasoning 1", "Fixture reasoning 2" },
            ((JArray)api.Requests[2].Json["messages"]!).OfType<JObject>()
                .Where(message => (string?)message["role"] == "assistant")
                .Select(message => (string)message["reasoning_content"]!).ToArray());
    }

    [TestMethod]
    [DataRow("OpenAI")]
    [DataRow("xAI")]
    public async Task StandardChatCompletions_DoNotSendForeignReasoningMetadata(string providerType)
    {
        using var api = new KnowledgeHttpServer(_ => Reply(FinalReply, "Provider-specific fixture reasoning"));
        var deepSeek = CreateProvider(api);
        var first = new AIChatRequest();
        first.Messages.Add(new AIChatMessage { Role = "user", Content = "Read project" });
        var response = await deepSeek.ExecuteChatAsync(first, CancellationToken.None);
        Assert.IsTrue(response.Success, response.Error);
        OpenAICompatibleProviderBase provider = providerType == "OpenAI" ? new OpenAIProvider() : new XAIProvider();
        provider.ApiKey = "fixture-key";
        provider.BaseUrl = api.BaseUrl;
        provider.DefaultModel = "fixture-model";
        var request = AssistantMaintenanceRequestBuilder.Continue(first, "Done", response.MessageMetadata, provider);
        request.Messages.Add(new AIChatMessage { Role = "user", Content = "Continue" });
        var continued = await provider.ExecuteChatAsync(request, CancellationToken.None);
        Assert.IsTrue(continued.Success, continued.Error);
        Assert.IsNull(((JArray)api.Requests[1].Json["messages"]!).OfType<JObject>()
            .Single(message => (string?)message["role"] == "assistant")["reasoning_content"]);
    }

    [TestMethod]
    public async Task Mistral_PreservesThinkingChunksAndExposesOnlyAnswerText()
    {
        var chunks = new JArray(
            new JObject
            {
                ["type"] = "thinking",
                ["thinking"] = new JArray(new JObject { ["type"] = "text", ["text"] = "Fixture reasoning" }),
                ["signature"] = "fixture-signature"
            },
            new JObject { ["type"] = "text", ["text"] = FinalReply });
        using var api = new KnowledgeHttpServer(_ =>
        {
            var payload = JObject.Parse(Reply(FinalReply, string.Empty).Body);
            payload["choices"]![0]!["message"]!["content"] = chunks.DeepClone();
            return new KnowledgeHttpResponse { Body = payload.ToString(Formatting.None) };
        });
        var provider = new MistralAIProvider { ApiKey = "fixture-key", BaseUrl = api.BaseUrl };
        var request = new AIChatRequest();
        request.Messages.Add(new AIChatMessage { Role = "user", Content = "Inspect project" });
        var first = await provider.ExecuteChatAsync(request, CancellationToken.None);
        Assert.IsTrue(first.Success, first.Error);
        Assert.AreEqual(FinalReply, first.Text);
        Assert.AreEqual(100L, first.Usage.TotalInputTokens);
        var continuation = AssistantMaintenanceRequestBuilder.Continue(request, first.Text, first.MessageMetadata, provider);
        continuation.Messages.Add(new AIChatMessage { Role = "user", Content = "Continue" });
        var second = await provider.ExecuteChatAsync(continuation, CancellationToken.None);
        Assert.IsTrue(second.Success, second.Error);
        var assistant = ((JArray)api.Requests[1].Json["messages"]!).OfType<JObject>()
            .Single(message => (string?)message["role"] == "assistant");
        Assert.IsTrue(JToken.DeepEquals(chunks, assistant["content"]));
    }

    [TestMethod]
    public async Task Anthropic_PreservesThinkingAndJsonTextWithoutInventingNativeToolCalls()
    {
        var content = new JArray(
            new JObject { ["type"] = "thinking", ["thinking"] = "Fixture reasoning", ["signature"] = "fixture-signature" },
            new JObject { ["type"] = "redacted_thinking", ["data"] = "fixture-redacted-data" },
            new JObject { ["type"] = "text", ["text"] = ToolReply });
        using var api = new KnowledgeHttpServer(_ => new KnowledgeHttpResponse
        {
            Body = new JObject
            {
                ["id"] = "fixture-message",
                ["type"] = "message",
                ["role"] = "assistant",
                ["model"] = "fixture-model",
                ["stop_reason"] = "end_turn",
                ["content"] = content.DeepClone(),
                ["usage"] = new JObject { ["input_tokens"] = 100, ["output_tokens"] = 10 }
            }.ToString(Formatting.None)
        });
        var provider = new AnthropicAIProvider { ApiKey = "fixture-key", BaseUrl = api.BaseUrl };
        var request = new AIChatRequest { MaxTokens = 32768 };
        request.Messages.Add(new AIChatMessage { Role = "user", Content = "Inspect project" });
        var first = await provider.ExecuteChatAsync(request, CancellationToken.None);
        Assert.IsTrue(first.Success, first.Error);
        Assert.AreEqual(ToolReply, first.Text);
        var prefix = AssistantChatRequestBuilder.Build("System", "Bootstrap", string.Empty,
            [new AssistantMessagePair { AssistantRequest = ToolReply, ToolApiResponse = "{\"ok\":true}", Metadata = first.MessageMetadata }],
            string.Empty, 40, 2, provider,
            new AssistantTokenBudget { MaxContextTokens = 128000, ApproximateCharactersPerToken = 4 }).Request;
        var second = await provider.ExecuteChatAsync(prefix, CancellationToken.None);
        Assert.IsTrue(second.Success, second.Error);
        var assistant = ((JArray)api.Requests[1].Json["messages"]!).OfType<JObject>()
            .Single(message => (string?)message["role"] == "assistant");
        var replay = (JArray)assistant["content"]!;
        Assert.IsTrue(JToken.DeepEquals(content, replay));
        Assert.AreEqual(3, replay.Count);
        Assert.IsTrue(JToken.DeepEquals(content, JArray.Parse(first.MessageMetadata.Values["Anthropic.content"])));
        var wireContent = ((JArray)api.Requests[1].Json["messages"]!).OfType<JObject>()
            .SelectMany(message => ((JArray)message["content"]!).OfType<JObject>()).ToArray();
        Assert.IsFalse(wireContent.Any(block => (string?)block["type"] is "tool_use" or "tool_result"));
        var toolReply = ((JArray)api.Requests[1].Json["messages"]!).Last!;
        Assert.AreEqual("user", (string?)toolReply["role"]);
        Assert.AreEqual("text", (string?)toolReply["content"]![0]!["type"]);
        StringAssert.Contains((string)toolReply["content"]![0]!["text"]!, "Tool API response:");
    }

    private static OpenAICompatibleProviderBase CreateProvider(KnowledgeHttpServer api, string providerType = "DeepSeek")
    {
        OpenAICompatibleProviderBase provider = providerType == "Kimi" ? new KimiAIProvider() : new DeepSeekAIProvider();
        provider.Name = "Fixture";
        provider.ApiKey = "fixture-key";
        provider.BaseUrl = api.BaseUrl;
        provider.TimeoutSeconds = 15;
        return provider;
    }

    private static KnowledgeHttpResponse Reply(string content, string reasoning)
    {
        return new KnowledgeHttpResponse
        {
            Body = new JObject
            {
                ["id"] = "fixture-completion",
                ["object"] = "chat.completion",
                ["created"] = 1,
                ["model"] = "fixture-model",
                ["choices"] = new JArray(new JObject
                {
                    ["index"] = 0,
                    ["finish_reason"] = "stop",
                    ["message"] = new JObject { ["role"] = "assistant", ["content"] = content, ["reasoning_content"] = reasoning }
                }),
                ["usage"] = new JObject { ["prompt_tokens"] = 100, ["completion_tokens"] = 10, ["total_tokens"] = 110 }
            }.ToString(Formatting.None)
        };
    }
}
