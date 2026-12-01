namespace FlowBlox.UICore.SubFlows;

public sealed class SubFlowGraphNode
{
    public SubFlowProject Project { get; init; } = new();
    public int Depth { get; init; }
    public double X { get; internal set; }
    public double Y { get; internal set; }
}
