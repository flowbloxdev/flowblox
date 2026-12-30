using FlowBlox.AIAssistant.Models;
using Newtonsoft.Json.Linq;

namespace FlowBlox.AIAssistant.Tools.Handler
{
    [ToolPurpose("Inspect current project metadata.", IncludeContractInBootstrap = true)]
    internal sealed class GetProjectMetadataHandler : ToolHandlerBase
    {
        public override AssistantScope Scope => AssistantScope.Project;

        public override string Name => "GetProjectMetadata";

        public override ToolDefinition Definition => ToolHandlerUtilities.CreateDefinition(
            Name,
            "Returns compact metadata for the project currently targeted by project tools.");

        public override Task<ToolResponse> HandleAsync(JObject args, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var project = ToolHandlerUtilities.GetProject();
            return Task.FromResult(ToolHandlerUtilities.Ok(new JObject
            {
                ["projectName"] = project.ProjectName ?? string.Empty,
                ["projectGuid"] = project.ProjectGuid,
                ["author"] = project.Author ?? string.Empty,
                ["description"] = project.ProjectDescription ?? string.Empty,
                ["notice"] = project.Notice ?? string.Empty,
                ["enableSessions"] = project.EnableSessions,
                ["isSkillProject"] = ToolHandlerUtilities.IsSkillProjectActive()
            }));
        }
    }
}
