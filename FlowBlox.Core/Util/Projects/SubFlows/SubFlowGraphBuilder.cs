namespace FlowBlox.Core.Util.Projects.SubFlows;

public sealed class SubFlowGraphBuilder
{
    private readonly Func<SubFlowReference, Task<SubFlowProject>> _load;

    public SubFlowGraphBuilder(Func<SubFlowReference, Task<SubFlowProject>> load) => _load = load;

    public async Task<SubFlowGraph> BuildAsync(
        SubFlowProject root,
        int maximumSubFlows,
        int maximumDepth,
        IEnumerable<string>? overrideKeys = null)
    {
        var nodes = new Dictionary<string, SubFlowGraphNode>(StringComparer.OrdinalIgnoreCase);
        var edges = new List<SubFlowGraphEdge>();
        var queue = new Queue<SubFlowGraphNode>();
        var first = new SubFlowGraphNode { Project = root };
        nodes.Add(root.Reference.Key, first);
        queue.Enqueue(first);
        var truncated = false;

        while (queue.TryDequeue(out var parent))
        {
            foreach (var reference in parent.Project.Children)
            {
                if (!nodes.ContainsKey(reference.Key))
                {
                    if (nodes.Count > maximumSubFlows || parent.Depth >= maximumDepth)
                    {
                        truncated = true;
                        continue;
                    }

                    var project = await _load(reference).ConfigureAwait(false);
                    var child = new SubFlowGraphNode
                    {
                        Project = project,
                        Depth = parent.Depth + 1
                    };
                    nodes.Add(reference.Key, child);
                    queue.Enqueue(child);
                }

                edges.Add(new SubFlowGraphEdge
                {
                    ParentKey = parent.Project.Reference.Key,
                    ChildKey = reference.Key,
                    Call = reference
                });
            }
        }

        var layers = nodes.Values.GroupBy(node => node.Depth).ToList();
        var width = layers.Max(layer => layer.Count()) * (SubFlowGraph.CardWidth + 48) + SubFlowGraph.Margin * 2;
        foreach (var layer in layers)
        {
            var x = (width - layer.Count() * (SubFlowGraph.CardWidth + 48) + 48) / 2;
            foreach (var node in layer)
            {
                node.X = x;
                node.Y = SubFlowGraph.Margin + node.Depth * (SubFlowGraph.CardHeight + 80);
                x += SubFlowGraph.CardWidth + 48;
            }
        }

        return new SubFlowGraph
        {
            Nodes = nodes.Values.ToList(),
            Edges = edges,
            UnmatchedOverrideKeys = overrideKeys?.Except(edges.Select(edge => edge.Call.OverrideKey))
                .Order(StringComparer.Ordinal).ToArray() ?? [],
            IsTruncated = truncated,
            Width = width,
            Height = SubFlowGraph.Margin * 2 + layers.Count * (SubFlowGraph.CardHeight + 80)
        };
    }
}
