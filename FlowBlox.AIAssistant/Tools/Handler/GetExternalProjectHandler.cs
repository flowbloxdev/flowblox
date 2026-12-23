using FlowBlox.AIAssistant.Models;
using Newtonsoft.Json.Linq;

namespace FlowBlox.AIAssistant.Tools.Handler
{
    [ToolPurpose("Inspect a Skill or Project Space project and its execution contract.")]
    internal sealed class GetExternalProjectHandler : ToolHandlerBase
    {
        public override string Name => "GetExternalProject";

        public override ToolDefinition Definition => ToolHandlerUtilities.CreateDefinition(
            Name,
            "Returns the input/output contract of a local Skill by exact name or a Project Space project by GUID. " +
            "Execute or debug a supplied Skill using its returned projectFile. " +
            "Input metadata defaultValue applies when its input parameter is omitted or empty.",
            new JObject
            {
                ["skillProjectName"] = "string? (exact local Skill name; alternative to projectSpaceGuid)",
                ["mode"] = "string? (distributedData|session; default: distributedData)",
                ["projectSpaceGuid"] = "string? (instead of skillProjectName)",
                ["versionSource"] = ProjectSpaceToolClient.VersionSourceArgument,
                ["projectSpaceVersion"] = ProjectSpaceToolClient.VersionNumberArgument,
                ["private"] = "bool? (private PS access using current login or remembered credentials; default false)",
                ["usageHint"] = ProjectSpaceToolClient.VersionOptionsHint
            });

        public override async Task<ToolResponse> HandleAsync(JObject args, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (!string.IsNullOrWhiteSpace(args.Value<string>("projectSpaceGuid")))
            {
                try
                {
                    if (!string.IsNullOrWhiteSpace(args.Value<string>("skillProjectName")))
                        return ToolHandlerUtilities.Fail("Provide either skillProjectName or projectSpaceGuid, not both.");
                    var project = await ProjectSpaceToolClient.LoadAsync(args, ct).ConfigureAwait(false);
                    var result = SkillProjectCatalog.ToJson(SkillProjectMetadataReader.Read(project, null));
                    result["projectSpaceGuid"] = project.ProjectSpaceGuid;
                    result["projectSpaceVersion"] = project.ProjectSpaceVersion;
                    result["outputs"] = JObject.FromObject(Core.Util.Projects.ProjectMetadataReader.Read(project).Outputs);
                    return ToolHandlerUtilities.Ok(result);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    return ToolHandlerUtilities.Fail(exception.Message);
                }
            }
            var skillProjectName = (args.Value<string>("skillProjectName") ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(skillProjectName))
                return ToolHandlerUtilities.Fail("skillProjectName or projectSpaceGuid is required.");

            var mode = (args.Value<string>("mode") ?? "distributedData").Trim();
            if (!SkillProjectCatalog.IsSupportedMode(mode))
            {
                return ToolHandlerUtilities.Fail(
                    $"Skill project mode '{mode}' is not supported. Supported modes: session, distributedData.");
            }

            var matches = SkillProjectCatalog.GetProjects(mode)
                .Where(project => string.Equals(
                    project.Value<string>("skillProjectName"),
                    skillProjectName,
                    StringComparison.OrdinalIgnoreCase))
                .Take(2)
                .ToList();
            if (matches.Count == 0)
                return ToolHandlerUtilities.Fail($"Skill project '{skillProjectName}' was not found in mode '{mode}'.");

            if (matches.Count > 1)
                return ToolHandlerUtilities.Fail($"Skill project name '{skillProjectName}' is ambiguous in mode '{mode}'.");

            return ToolHandlerUtilities.Ok(matches[0]);
        }
    }
}
