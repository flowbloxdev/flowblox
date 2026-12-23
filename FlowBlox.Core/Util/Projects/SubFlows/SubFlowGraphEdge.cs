namespace FlowBlox.Core.Util.Projects.SubFlows;

public sealed class SubFlowGraphEdge
{
    public string ParentKey { get; init; } = string.Empty;
    public string ChildKey { get; init; } = string.Empty;
    public SubFlowReference Call { get; init; } = new();
}
