using FlowBlox.AIAssistant.Models;
using FlowBlox.AIAssistant.Services;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Base;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBloxTest.Services;
using Newtonsoft.Json.Linq;

namespace FlowBloxTest.AIAssistant;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class AssistantSnapshotAttachmentTests
{
    [TestMethod]
    [DataRow(null)]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ProjectAttachment_IsHashBasedAcrossRestoreRegardlessOfLegacyOption(bool? legacyOption)
    {
        var previousProject = FlowBloxProjectManager.Instance.ActiveProject;
        var project = new FlowBloxProject();
        var configurationJson = new JObject { ["EnableAutomaticAdjustment"] = false };
        if (legacyOption.HasValue)
            configurationJson["AttachProjectJsonAutomatically"] = legacyOption.Value;
        var parsed = AssistantConfigurationJson.Parse(configurationJson.ToString());
        Assert.IsFalse(parsed.HasError, parsed.Error);
        Assert.IsNull(JObject.Parse(AssistantConfigurationJson.Serialize(parsed.Configuration))["AttachProjectJsonAutomatically"]);
        var executor = new RecordingAiExecutor();
        var service = new AiAssistantService(executor, new EmptyToolApi(), configurationProvider: () => parsed.Configuration);
        try
        {
            FlowBloxProjectManager.Instance.ActiveProject = project;
            project.ProjectName = "Initial snapshot";
            await service.ExecutePromptAsync("Inspect the project", CancellationToken.None);
            Assert.AreEqual(project.ProjectName, AttachedProject(executor.ChatRequests.Last())?.Value<string>("ProjectName"));

            var history = new AiAssistantHistoryDocument();
            service.UpdateHistorySessionMetadata(history);
            Assert.IsFalse(string.IsNullOrWhiteSpace(history.LastContextJsonHash));
            service.RestoreSession(history);
            await service.ExecutePromptAsync("Inspect unchanged state", CancellationToken.None);
            Assert.IsNull(AttachedProject(executor.ChatRequests.Last()));

            project.ProjectName = "Changed snapshot";
            await service.ExecutePromptAsync("Inspect changed state", CancellationToken.None);
            Assert.AreEqual(project.ProjectName, AttachedProject(executor.ChatRequests.Last())?.Value<string>("ProjectName"));
        }
        finally
        {
            service.ResetSession();
            FlowBloxProjectManager.Instance.ActiveProject = previousProject;
        }
    }

    private static JObject? AttachedProject(AIChatRequest request)
    {
        var prompt = request.Messages.Last(message => message.Role == "user").Content;
        const string marker = "Current project JSON:";
        var index = prompt.IndexOf(marker, StringComparison.Ordinal);
        return index < 0 ? null : JObject.Parse(prompt[(index + marker.Length)..].Trim());
    }
}
