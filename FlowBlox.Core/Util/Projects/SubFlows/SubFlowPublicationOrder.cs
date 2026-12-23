namespace FlowBlox.Core.Util.Projects.SubFlows;

public sealed class SubFlowPublicationOrder
{
    private readonly Dictionary<string, string> _keys;
    private readonly ILookup<string, string> _dependencies;
    private readonly string _root;

    public SubFlowPublicationOrder(SubFlowGraph graph)
    {
        _keys = graph.Nodes.ToDictionary(node => node.Project.Reference.Key, node => Key(node.Project), StringComparer.OrdinalIgnoreCase);
        _root = Key(graph.Nodes[0].Project);
        _dependencies = graph.Edges.ToLookup(edge => _keys[edge.ParentKey], edge => _keys[edge.ChildKey], StringComparer.OrdinalIgnoreCase);
    }

    public static string Key(SubFlowProject project)
    {
        var file = LocalFile(project);
        return string.IsNullOrWhiteSpace(file) ? project.Reference.Key : Path.GetFullPath(file);
    }

    public static string LocalFile(SubFlowProject project) => string.IsNullOrWhiteSpace(project.LocalWorkingFile)
        ? project.Reference.FilePath : project.LocalWorkingFile;

    public string ResolveKey(string graphKey) => _keys[graphKey];

    public IReadOnlyList<string>? GetOrder(IEnumerable<string> selectedKeys)
    {
        var selected = selectedKeys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var completed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var active = new List<string>();
        var ordered = new List<string>();
        return Visit(_root, selected, completed, active, ordered) ? ordered : null;
    }

    private bool Visit(
        string key,
        HashSet<string> selected,
        HashSet<string> completed,
        List<string> active,
        List<string> ordered)
    {
        if (completed.Contains(key))
            return true;
        var cycleStart = active.FindIndex(item => StringComparer.OrdinalIgnoreCase.Equals(item, key));
        if (cycleStart >= 0)
            return !active.Skip(cycleStart).Any(selected.Contains);
        active.Add(key);

        foreach (var child in _dependencies[key])
        {
            if (!Visit(child, selected, completed, active, ordered))
                return false;
        }

        active.RemoveAt(active.Count - 1);
        completed.Add(key);
        if (selected.Contains(key))
            ordered.Add(key);
        return true;
    }
}
