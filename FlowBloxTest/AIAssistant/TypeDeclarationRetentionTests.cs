using FlowBlox.AIAssistant.Builder;
using FlowBlox.AIAssistant.Models;
using FlowBlox.AIAssistant.Services;
using FlowBlox.AIAssistant.Tools;
using FlowBlox.AIAssistant.Tools.Handler;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.FlowBlocks.IO;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util.Compression;
using FlowBloxTest.Services;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FlowBloxTest.AIAssistant;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class TypeDeclarationRetentionTests
{
    private const string Final = """{"assistantMessage":"Done","final":true,"toolCalls":[]}""";

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ReusedBaseMembers_RemainAvailableAfterTheirSourceLeavesHistoryAndSessionIsRestored(bool batch)
    {
        var executor = batch
            ? new QueuedAiExecutor(
                Round(new JObject
                {
                    ["toolName"] = "BatchExecuteToolRequests",
                    ["arguments"] = new JObject { ["requests"] = new JArray(Call(typeof(TableReaderFlowBlock)), Call(typeof(FileWriterFlowBlock))) }
                }),
                Round(new JObject { ["toolName"] = "GetProjectJson", ["arguments"] = new JObject() }), Final)
            : new QueuedAiExecutor(Round(Call(typeof(TableReaderFlowBlock))), Round(Call(typeof(FileWriterFlowBlock))), Final);
        var service = CreateService(executor, 1);
        AiAssistantHistoryDocument saved;
        try
        {
            var result = await service.ExecutePromptAsync("Inspect metadata", CancellationToken.None);
            Assert.IsTrue(result.Success, string.Join("; ", result.Errors));
            saved = new AiAssistantHistoryDocument();
            service.UpdateHistorySessionMetadata(saved);
            var pairs = saved.SessionMessages.OfType<AssistantMessagePair>().ToArray();
            var first = AssistantToolResultContext.ParseResults(pairs[0].ToolApiResponse).Single()["Result"]!;
            var reader = batch ? first["batchResults"]![0]!["result"]! : first;
            var writer = batch ? first["batchResults"]![1]!["result"]!
                : AssistantToolResultContext.ParseResults(pairs[1].ToolApiResponse).Single()["Result"]!;
            var readerKind = TypeDescriptionCompactionLayerTests.Expand((JObject)reader)["kind"]!;
            var writerKind = TypeDescriptionCompactionLayerTests.Expand((JObject)writer)["kind"]!;
            Assert.IsTrue(readerKind["properties"]!.Any(property => property.Value<string>("name") == "ActivationConditions"));
            Assert.IsFalse(writerKind["properties"]!.Any(property => property.Value<string>("name") == "ActivationConditions"),
                "A second derived type must reference already supplied base properties instead of repeating them.");
            Assert.IsTrue(writerKind["properties"]!.Any(property => property.Value<string>("name") == "Name" &&
                property.Value<string>("declaringType") == Compact(typeof(BaseSingleResultFlowBlock))),
                "An override from a newly encountered intermediate base must remain available.");
            Assert.IsTrue(writerKind["omitted"]!.Any(item => item.Value<string>("type") == Compact(typeof(BaseFlowBlock))));
            Assert.IsTrue(saved.SummarizedMessageCount >= 2, "The original reader response must have left active history.");
            Assert.IsFalse(executor.ChatRequests.Last().Messages.Where(message => message.Role != "summary").Any(message =>
                message.Content.Contains(pairs[0].ToolApiResponse, StringComparison.Ordinal)));
            foreach (var baseType in new[] { typeof(BaseFlowBlock), typeof(BaseResultFlowBlock) })
            {
                var retained = saved.RetainedContents.Single(content => content.Key == Key(baseType));
                Assert.IsTrue(executor.ChatRequests.Last().SystemMessages.Any(message => message.Content == retained.Content));
                var declaration = TypeDescriptionCompactionLayerTests.Expand(JObject.Parse(retained.Content.Split('\n', 2)[1]));
                var requiredMember = baseType == typeof(BaseFlowBlock) ? "ActivationConditions" : "OutputIgnoreDuplicates";
                Assert.IsTrue(declaration["kind"]!["properties"]!.Any(property => property.Value<string>("name") == requiredMember));
            }
            var systemDeclarations = saved.RetainedContents.Where(content => content.Kind == AssistantSystemMessageKind.TypeInfo)
                .Select(content => JObject.Parse(content.Content.Split('\n', 2)[1])["kind"]!).ToArray();
            var availableTypes = systemDeclarations.Select(declaration => declaration.Value<string>("fullName")).ToHashSet();
            foreach (var declaration in systemDeclarations)
            {
                foreach (var dependency in declaration["omitted"]?.Children<JObject>() ?? [])
                    Assert.IsTrue(availableTypes.Contains(dependency.Value<string>("type")), "Every omitted base must have a retained definition.");
            }
        }
        finally
        {
            service.ResetSession();
        }

        var restoredExecutor = new QueuedAiExecutor(Final);
        service = CreateService(restoredExecutor, 1);
        try
        {
            service.RestoreSession(JsonConvert.DeserializeObject<AiAssistantHistoryDocument>(JsonConvert.SerializeObject(saved))!);
            await service.ExecutePromptAsync("Continue", CancellationToken.None);
            foreach (var baseType in new[] { typeof(BaseFlowBlock), typeof(BaseResultFlowBlock) })
            {
                var retained = saved.RetainedContents.Single(content => content.Key == Key(baseType));
                Assert.IsTrue(restoredExecutor.ChatRequests.Last().SystemMessages.Any(message => message.Content == retained.Content));
            }
        }
        finally
        {
            service.ResetSession();
        }
    }

    [TestMethod]
    public async Task ReusingBaseMembers_DoesNotInsertSystemMessagesDuringWorkingHistory()
    {
        var executor = new QueuedAiExecutor(Round(Call(typeof(TableReaderFlowBlock))), Round(Call(typeof(FileWriterFlowBlock))), Final);
        var service = CreateService(executor, 20);
        try
        {
            await service.ExecutePromptAsync("Inspect without a context transition", CancellationToken.None);
            Assert.IsFalse(executor.Requests.Any(request => request.Source == "FlowBloxAIAssistantSummary"));
            var originalPrefix = executor.ChatRequests[0].SystemMessages.Select(message => message.Content).ToArray();
            foreach (var request in executor.ChatRequests.Skip(1))
                CollectionAssert.AreEqual(originalPrefix, request.SystemMessages.Select(message => message.Content).ToArray());
            var saved = new AiAssistantHistoryDocument();
            service.UpdateHistorySessionMetadata(saved);
            Assert.IsFalse(saved.RetainedContents.Any(content => content.Kind == AssistantSystemMessageKind.TypeInfo));
        }
        finally
        {
            service.ResetSession();
        }
    }

    private static AiAssistantService CreateService(QueuedAiExecutor executor, int latestMessages)
    {
        FlowBloxProjectManager.Instance.ActiveProject = new FlowBloxProject();
        var configuration = new AssistantConfiguration
        {
            MaxLatestMessages = latestMessages,
            MinLatestMessages = 1,
            MaxContextTokens = 1000000,
            MaxSummaryTokens = 100000,
            EnableAutomaticAdjustment = false,
            AttachProjectJsonAutomatically = false
        };
        var definition = new GetTypeKindsInfoHandler().Definition;
        var service = new AiAssistantService(executor, new DefaultToolApi(), configurationProvider: () => configuration);
        service.RestoreSession(new AiAssistantHistoryDocument
        {
            RetainedContents = [new AssistantRetainedContent
            {
                Key = GetToolDefinitionsHandler.GetRetentionKey(definition.Name),
                Kind = AssistantSystemMessageKind.ToolDefinition,
                Content = "Tool contract:\n" + JObject.FromObject(definition).ToString(Formatting.None)
            }]
        });
        return service;
    }

    private static JObject Call(Type type) => new()
    {
        ["toolName"] = "GetTypeKindsInfo",
        ["arguments"] = new JObject { ["typeFullName"] = type.FullName }
    };

    private static string Round(JObject call) => new JObject
    {
        ["assistantMessage"] = "Inspect metadata",
        ["final"] = false,
        ["toolCalls"] = new JArray(call)
    }.ToString(Formatting.None);

    private static string Compact(Type type) => AiAssistantTypeAliasHelper.CompressTypeName(type.FullName!);
    private static string Key(Type type) => "type-info:" + type.FullName;
}
