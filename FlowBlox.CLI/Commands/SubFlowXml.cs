using System.Xml.Linq;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Util.Projects.SubFlows;

namespace FlowBlox.CLI.Commands;

internal static class SubFlowXml
{
    public static XElement Create(SubFlowGraph graph)
    {
        var nodes = graph.Nodes.ToDictionary(node => node.Project.Reference.Key, StringComparer.OrdinalIgnoreCase);
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return new XElement("subflows",
            new XAttribute("truncated", graph.IsTruncated),
            WriteProject(graph.Nodes[0].Project, nodes, visited),
            graph.UnmatchedOverrideKeys.Count == 0 ? null : new XElement("overridesOutsideTree",
                graph.UnmatchedOverrideKeys.Select(key => new XElement("override", new XAttribute("key", key)))));
    }

    private static XElement WriteProject(
        SubFlowProject project,
        Dictionary<string, SubFlowGraphNode> nodes,
        HashSet<string> visited)
    {
        var id = project.Reference.Key;
        if (!visited.Add(id))
            return new XElement("project", new XAttribute("ref", id));

        return new XElement("project",
            new XAttribute("id", id),
            new XAttribute("name", project.Name),
            new XAttribute("unavailable", project.IsUnavailable),
            new XAttribute("metadataUnavailable", project.MetadataUnavailable),
            project.Children.Select(reference => WriteCall(reference, nodes, visited)));
    }

    private static XElement WriteCall(
        SubFlowReference reference,
        Dictionary<string, SubFlowGraphNode> nodes,
        HashSet<string> visited)
    {
        var child = nodes.GetValueOrDefault(reference.Key)?.Project;
        var selected = reference.Override;
        var source = selected?.Source ?? reference.VersionSource;
        return new XElement("call",
            new XAttribute("block", reference.BlockName),
            Attribute("key", reference.OverrideKey),
            Attribute("callerGuid", reference.CallerGuid == Guid.Empty ? null : reference.CallerGuid.ToString("N")),
            Attribute("callerVersion", reference.CallerVersion),
            Attribute("targetGuid", reference.IsRemote ? reference.ProjectGuid : null),
            Attribute("endpoint", reference.IsRemote ? reference.Endpoint : null),
            Attribute("configuredSource", reference.VersionSource),
            Attribute("configuredVersion", reference.Version),
            Attribute("overrideSource", selected?.Source),
            Attribute("overrideVersion", selected?.Version),
            Attribute("workingCopyMode", selected?.Source == ProjectSpaceVersionSource.Working ? selected.WorkingCopyMode : null),
            Attribute("effectiveSource", EffectiveSource(child, source)),
            Attribute("effectiveVersion", child?.ResolvedVersion),
            Attribute("localFile", child?.LocalWorkingFile is { Length: > 0 } file ? file
                : reference.FilePath.Length > 0 ? reference.FilePath : null),
            child == null ? null : WriteProject(child, nodes, visited));
    }

    private static string EffectiveSource(SubFlowProject? child, ProjectSpaceVersionSource? source)
    {
        if (child == null || child.IsUnavailable)
            return "unavailable";
        if (!string.IsNullOrEmpty(child.LocalWorkingFile))
            return "local-working";
        if (child.ResolvedVersion.HasValue && child.Reference.IsRemote)
            return "stable";
        if (!child.Reference.IsRemote)
            return "local-file";
        return source == ProjectSpaceVersionSource.Manual ? "unresolved" : "remote-working";
    }

    private static XAttribute? Attribute(string name, object? value) => value == null ? null : new XAttribute(name, value);
}
