using FlowBlox.AIAssistant.Builder;
using FlowBlox.AIAssistant.Models;
using FlowBlox.AIAssistant.Services;
using FlowBlox.AIAssistant.Tools;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Base;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBloxTest.Services;
using Microsoft.SemanticKernel.ChatCompletion;
using Newtonsoft.Json;

namespace FlowBloxTest.AIAssistant;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class AssistantRequestPrefixTests
{
    private const string ReadProject = """{"assistantMessage":"Read project","final":false,"toolCalls":[{"toolName":"GetProjectJson","arguments":{}}]}""";
    private const string Final = """{"assistantMessage":"Done","final":true,"toolCalls":[]}""";

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ToolRounds_AppendToThePreviouslySentMessagesWithoutSyntheticUserPrompts(bool native)
    {
        FlowBloxProjectManager.Instance.ActiveProject = new FlowBloxProject();
        var executor = new QueuedAiExecutor(ReadProject, ReadProject, Final);
        var service = CreateService(executor, native);
        try
        {
            var result = await service.ExecutePromptAsync("Inspect this project", CancellationToken.None);
            Assert.IsTrue(result.Success, string.Join("; ", result.Errors));
            Assert.AreEqual(3, executor.ChatRequests.Count);
            foreach (var request in executor.ChatRequests.Skip(1))
            {
                Assert.AreEqual("tool", request.Messages.Last().Role);
                Assert.AreEqual(1, request.Messages.Count(message => message.Role == "user"));
            }
            for (var index = 1; index < executor.ChatRequests.Count; index++)
                AssertPrefix(executor.ChatRequests[index - 1], executor.ChatRequests[index]);
        }
        finally
        {
            service.ResetSession();
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task FormatCorrection_RemainsInTheSentPrefixAndSurvivesHistoryRestore(bool native)
    {
        FlowBloxProjectManager.Instance.ActiveProject = new FlowBloxProject();
        var executor = new QueuedAiExecutor("{invalid JSON", ReadProject, ReadProject, Final);
        var service = CreateService(executor, native);
        AiAssistantHistoryDocument saved;
        string feedback;
        try
        {
            var result = await service.ExecutePromptAsync("Inspect this project", CancellationToken.None);
            Assert.IsTrue(result.Success, string.Join("; ", result.Errors));
            feedback = executor.ChatRequests[1].Messages.Last().Content;
            Assert.AreEqual("user", executor.ChatRequests[1].Messages.Last().Role);
            StringAssert.Contains(feedback, "{invalid JSON");
            for (var index = 1; index < executor.ChatRequests.Count; index++)
                AssertPrefix(executor.ChatRequests[index - 1], executor.ChatRequests[index]);
            saved = new AiAssistantHistoryDocument();
            service.UpdateHistorySessionMetadata(saved);
            Assert.AreEqual(1, saved.SessionMessages.OfType<AssistantSingleMessage>().Count(message =>
                message.Role == "user" && message.Message == feedback));
        }
        finally
        {
            service.ResetSession();
        }

        var restoredExecutor = new QueuedAiExecutor(Final);
        service = CreateService(restoredExecutor, native);
        try
        {
            service.RestoreSession(JsonConvert.DeserializeObject<AiAssistantHistoryDocument>(JsonConvert.SerializeObject(saved))!);
            var result = await service.ExecutePromptAsync("Continue the inspection", CancellationToken.None);
            Assert.IsTrue(result.Success, string.Join("; ", result.Errors));
            Assert.AreEqual(1, restoredExecutor.ChatRequests.Single().Messages.Count(message =>
                message.Role == "user" && message.Content == feedback));
        }
        finally
        {
            service.ResetSession();
        }
    }

    private static void AssertPrefix(AIChatRequest previous, AIChatRequest next)
    {
        var previousMessages = AIChatHistoryBuilder.Build(previous).Select(message => JsonConvert.SerializeObject(message)).ToArray();
        var nextMessages = AIChatHistoryBuilder.Build(next).Take(previousMessages.Length).Select(message => JsonConvert.SerializeObject(message)).ToArray();
        CollectionAssert.AreEqual(previousMessages, nextMessages,
            "Previously sent provider messages, including native calls and IDs, must remain an unchanged prefix.");
    }

    private static AiAssistantService CreateService(QueuedAiExecutor executor, bool native)
    {
        var configuration = new AssistantConfiguration
        {
            MaxToolRounds = 5,
            MaxLatestMessages = 50,
            MinLatestMessages = 1,
            MaxContextTokens = 1000000,
            EnableAutomaticAdjustment = false,
            AttachProjectJsonAutomatically = false
        };
        configuration.Providers.Add(new HistoryProvider { Native = native });
        return new AiAssistantService(executor, new DefaultToolApi(), configurationProvider: () => configuration);
    }

    private sealed class HistoryProvider : AIProviderBase
    {
        public bool Native { get; set; }
        public override string ProviderType => "PrefixTest";
        public override bool SupportsNativeFunctionCallHistory => Native;

        protected override Task<AIResponse> ExecuteChatCoreAsync(AIChatRequest request, CancellationToken ct)
        {
            throw new NotSupportedException();
        }
    }
}
