namespace FlowBlox.Core.Util.Projects.SubFlows;

public sealed class SubFlowGraph
{
    public const double CardWidth = 280;
    public const double CardHeight = 190;
    public const double Margin = 600;
    public DateTimeOffset RetrievedAt { get; init; } = DateTimeOffset.UtcNow;
    public IReadOnlyList<SubFlowGraphNode> Nodes { get; init; } = [];
    public IReadOnlyList<SubFlowGraphEdge> Edges { get; init; } = [];
    public IReadOnlyList<string> UnmatchedOverrideKeys { get; init; } = [];
    public bool IsTruncated { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
}
