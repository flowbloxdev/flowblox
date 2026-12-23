using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Enums;

namespace FlowBlox.Core.Util.Projects.SubFlows;

public sealed class SubFlowReference
{
    public string FilePath { get; init; } = string.Empty;
    public string ProjectGuid { get; init; } = string.Empty;
    public string Endpoint { get; init; } = string.Empty;
    public int? Version { get; init; }
    public ProjectSpaceVersionSource? VersionSource { get; init; }
    public string BlockName { get; init; } = string.Empty;
    public Guid CallerGuid { get; init; }
    public int? CallerVersion { get; init; }
    public ProjectSpaceDependencyOverride? Override { get; internal set; }
    public string DynamicName { get; init; } = string.Empty;

    public bool IsRemote => !string.IsNullOrEmpty(ProjectGuid);
    public string? OverrideKey => IsRemote && CallerGuid != Guid.Empty && !string.IsNullOrWhiteSpace(BlockName)
        ? ProjectSpaceDependencyOverride.Key(Endpoint, ProjectGuid, CallerGuid, CallerVersion, BlockName)
        : null;
    public string SelectionKey => IsRemote
        ? $"ps:{Endpoint.TrimEnd('/').ToLowerInvariant()}:{ProjectGuid.Replace("-", "").ToLowerInvariant()}:{VersionSource?.ToString() ?? "explicit"}:{Version?.ToString() ?? "working"}"
        : !string.IsNullOrEmpty(FilePath) ? "file:" + FilePath.ToUpperInvariant() : "dynamic:" + DynamicName;
    public string Key => Override == null ? SelectionKey
        : $"{SelectionKey}:{Override.Source}:{Override.Version}:{Override.WorkingCopyMode}:{Override.LocalWorkingFile}";

    public static SubFlowReference ForProject(FlowBloxProject project) => new()
    {
        FilePath = project.ProjectFilePath,
        Version = project.ProjectSpaceVersion,
        DynamicName = project.ProjectGuid.ToString("N")
    };
}
