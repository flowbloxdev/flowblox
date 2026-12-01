using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;

namespace FlowBlox.UICore.SubFlows;

public sealed class SubFlowProject
{
    public SubFlowReference Reference { get; init; } = new();
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Notice { get; init; } = string.Empty;
    public bool IsUnavailable { get; init; }
    public bool MetadataUnavailable { get; init; }
    public FbProjectResult? SpaceProject { get; init; }
    public IReadOnlyList<SubFlowReference> Children { get; init; } = [];
}
