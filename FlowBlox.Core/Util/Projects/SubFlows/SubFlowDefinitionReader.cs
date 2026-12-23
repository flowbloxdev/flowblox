using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.FlowBlocks;
using Newtonsoft.Json.Linq;
using System.IO;

namespace FlowBlox.Core.Util.Projects.SubFlows;

internal static class SubFlowDefinitionReader
{
    internal static IReadOnlyList<SubFlowReference> ReadReferences(JObject project, string? projectDirectory, string endpoint, int? callerVersion)
    {
        var blocks = project["FlowBlocks"];
        var items = blocks as JArray ?? (blocks as JObject)?["$values"] as JArray;
        if (items == null)
            return [];

        var definitions = project.Descendants().OfType<JObject>()
            .Where(item => item["$id"] != null)
            .ToDictionary(item => item.Value<string>("$id")!);
        return items.OfType<JObject>()
            .Select(item => item.Value<string>("$ref") is string id ? definitions.GetValueOrDefault(id) : item)
            .OfType<JObject>()
            .Where(block => block.Value<string>("$type")?.Split(',')[0].EndsWith("." + nameof(ExecuteProjectFlowBlock), StringComparison.Ordinal) == true)
            .Select(block =>
            {
                var name = block.Value<string>("Name") ?? string.Empty;
                var version = block.Value<int?>(nameof(ExecuteProjectFlowBlock.ProjectSpaceVersion));
                var versionUsesField = block[nameof(ExecuteProjectFlowBlock.PropertySelectedFieldMap)] is JObject fields
                    && fields.ContainsKey(nameof(ExecuteProjectFlowBlock.ProjectSpaceVersion));
                var source = Enum.TryParse<ProjectSpaceVersionSource>(block.Value<string>(nameof(ExecuteProjectFlowBlock.VersionSource)), out var parsed)
                    ? parsed
                    : version.HasValue || versionUsesField ? ProjectSpaceVersionSource.Manual : ProjectSpaceVersionSource.LatestStableOrWorking;
                return CreateReference(
                    block.Value<string>(nameof(ExecuteProjectFlowBlock.ProjectSpaceGuid)),
                    block.Value<string>(nameof(ExecuteProjectFlowBlock.ProjectFile)),
                    source,
                    version,
                    name,
                    project.Value<string>("ProjectGuid"),
                    callerVersion,
                    projectDirectory,
                    endpoint);
            }).ToArray();
    }

    internal static SubFlowReference CreateReference(
        string? guidValue,
        string? file,
        ProjectSpaceVersionSource source,
        int? version,
        string blockName,
        string? parentGuid,
        int? callerVersion,
        string? projectDirectory,
        string endpoint)
    {
        if (Guid.TryParse(guidValue, out var guid))
            return new SubFlowReference
            {
                ProjectGuid = guid.ToString("N"),
                Version = source == ProjectSpaceVersionSource.Manual ? version : null,
                VersionSource = source,
                Endpoint = endpoint,
                BlockName = blockName,
                CallerGuid = Guid.TryParse(parentGuid, out var caller) ? caller : Guid.Empty,
                CallerVersion = callerVersion
            };

        if (string.IsNullOrWhiteSpace(guidValue) && !string.IsNullOrWhiteSpace(file))
        {
            if (!string.IsNullOrWhiteSpace(projectDirectory))
            {
                file = file.Replace("${ProjectDir}", projectDirectory, StringComparison.OrdinalIgnoreCase)
                    .Replace("$Project::Directory", projectDirectory, StringComparison.OrdinalIgnoreCase);
                if (!file.Contains('$'))
                    return new SubFlowReference { FilePath = Path.GetFullPath(file, projectDirectory), Endpoint = endpoint, BlockName = blockName };
            }
            else if (!file.Contains('$') && Path.IsPathFullyQualified(file))
                return new SubFlowReference { FilePath = file, Endpoint = endpoint, BlockName = blockName };
        }

        return new SubFlowReference { DynamicName = parentGuid + ":" + blockName, BlockName = blockName };
    }
}
