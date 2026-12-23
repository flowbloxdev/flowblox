using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;

namespace FlowBlox.Core.Util.Projects.SubFlows;

public sealed class SubFlowProject
{
    public SubFlowReference Reference { get; init; } = new();
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Notice { get; init; } = string.Empty;
    public bool IsUnavailable { get; init; }
    public bool MetadataUnavailable { get; init; }
    public FbProjectResult? SpaceProject { get; init; }
    public int? ResolvedVersion { get; init; }
    public string LocalWorkingFile { get; init; } = string.Empty;
    public IReadOnlyList<SubFlowReference> Children { get; init; } = [];
}
