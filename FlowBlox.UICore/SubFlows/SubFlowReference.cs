using FlowBlox.Core.Models.Project;

namespace FlowBlox.UICore.SubFlows;

public sealed class SubFlowReference
{
    public string FilePath { get; init; } = string.Empty;
    public string ProjectGuid { get; init; } = string.Empty;
    public string Endpoint { get; init; } = string.Empty;
    public int? Version { get; init; }
    public string DynamicName { get; init; } = string.Empty;

    public bool IsRemote => !string.IsNullOrEmpty(ProjectGuid);
    public string Key => IsRemote
        ? $"ps:{Endpoint.TrimEnd('/').ToLowerInvariant()}:{ProjectGuid.Replace("-", "").ToLowerInvariant()}:{Version?.ToString() ?? "working"}"
        : !string.IsNullOrEmpty(FilePath) ? "file:" + FilePath.ToUpperInvariant() : "dynamic:" + DynamicName;

    public static SubFlowReference ForProject(FlowBloxProject project) => new()
    {
        FilePath = project.ProjectFilePath,
        Version = project.ProjectSpaceVersion,
        DynamicName = project.ProjectGuid.ToString("N")
    };
}
