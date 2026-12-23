using FlowBlox.Core.Authentication;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Project.Launcher;

namespace FlowBlox.Core.Util.Projects.SubFlows;

public sealed class SubFlowVersionSelection
{
    private readonly Dictionary<string, Task<HashSet<Guid>>> _ownership;
    private readonly IReadOnlyList<ProjectShortcut> _localProjects;

    public SubFlowVersionSelection(IEnumerable<SubFlowReference> references)
    {
        _ownership = references.Where(reference => reference.OverrideKey != null)
            .Select(reference => reference.Endpoint)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToDictionary(endpoint => endpoint,
                endpoint => ProjectSpaceOwnership.ReadAsync(endpoint, FlowBloxAccountManager.Instance.GetUserToken(endpoint)),
                StringComparer.OrdinalIgnoreCase);
        var directory = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsProjectDir).Value;
        _localProjects = _ownership.Count == 0 ? [] : ProjectShortcut.ReadFiles(LocalProjectFiles.Enumerate(directory))
            .Where(shortcut => !shortcut.ProjectSpaceVersion.HasValue).ToArray();
    }

    public async Task<bool> IsOwnedAsync(SubFlowReference reference)
    {
        if (reference.OverrideKey == null || !Guid.TryParse(reference.ProjectGuid, out var guid)
            || !_ownership.TryGetValue(reference.Endpoint, out var owned))
            return false;

        return (await owned.ConfigureAwait(false)).Contains(guid);
    }

    public string? FindLocalWorkingFile(SubFlowReference reference)
    {
        var target = new ProjectShortcut { ProjectSpaceGuid = reference.ProjectGuid, ApiEndpoint = reference.Endpoint };
        return target.FindLocalVariants(_localProjects).FirstOrDefault()?.ProjectFile;
    }

    public static ProjectSpaceDependencyOverride WorkingOverride(ProjectSpaceWorkingCopyMode mode, string? localWorkingFile) => new()
    {
        Source = ProjectSpaceVersionSource.Working,
        WorkingCopyMode = mode,
        LocalWorkingFile = mode == ProjectSpaceWorkingCopyMode.Remote ? null : localWorkingFile
    };

    public static IEnumerable<(SubFlowProject Parent, SubFlowReference Reference, SubFlowProject Child)> GetCalls(SubFlowGraph graph)
    {
        var nodes = graph.Nodes.ToDictionary(node => node.Project.Reference.Key, StringComparer.OrdinalIgnoreCase);
        foreach (var edge in graph.Edges)
            yield return (nodes[edge.ParentKey].Project, edge.Call, nodes[edge.ChildKey].Project);
    }
}
