using FlowBlox.AIAssistant.Models;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util.Json;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FlowBlox.AIAssistant.Tools.Handler;

[ToolPurpose("Inspect the JSON of a Project Space example.")]
internal sealed class GetExternalProjectJsonHandler : ToolHandlerBase
{
    public override AssistantScope Scope => AssistantScope.Project;

    public override string Name => "GetExternalProjectJson";

    public override ToolDefinition Definition => ToolHandlerUtilities.CreateDefinition(
        Name,
        "Returns a read-only JSON export of a Project Space project.",
        new JObject
        {
            ["projectSpaceGuid"] = "string (required Project Space project GUID)",
            ["versionSource"] = ProjectSpaceToolClient.VersionSourceArgument,
            ["projectSpaceVersion"] = ProjectSpaceToolClient.VersionNumberArgument,
            ["private"] = "bool? (private Project Space access)"
        });

    public override async Task<ToolResponse> HandleAsync(JObject args, CancellationToken ct)
    {
        try
        {
            var project = await ProjectSpaceToolClient.LoadAsync(args, ct).ConfigureAwait(false);
            using var registry = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);

            var payload = new JObject
            {
                ["projectJson"] = JsonConvert.SerializeObject(project, JsonSettings.ProjectExportForAiAssistant()),
                ["flowBlockCount"] = project.FlowBlocks?.Count ?? 0,
                ["managedObjectCount"] = project.ManagedObjects?.Count ?? 0,
                ["projectSpaceGuid"] = project.ProjectSpaceGuid,
                ["projectSpaceVersion"] = project.ProjectSpaceVersion
            };

            return ToolHandlerUtilities.Ok(payload);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return ToolHandlerUtilities.Fail(exception.Message);
        }
    }
}
