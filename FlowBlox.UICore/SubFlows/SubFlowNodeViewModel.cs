using FlowBlox.Core.Util.Projects.SubFlows;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Util.Resources;

namespace FlowBlox.UICore.SubFlows;

public sealed class SubFlowNodeViewModel
{
    private readonly bool _allowProjectOpen;
    public SubFlowGraphNode Node { get; }

    public SubFlowNodeViewModel(SubFlowGraphNode node, bool allowProjectOpen = true)
    {
        Node = node;
        _allowProjectOpen = allowProjectOpen;
    }
    public string Name => string.IsNullOrWhiteSpace(Node.Project.Name) ? Text("Unavailable") : Node.Project.Name;
    public string Description => Node.Project.IsUnavailable ? Text("Unavailable") : Node.Project.Description;
    public bool CanRead => !Node.Project.IsUnavailable;
    public bool CanOpen => _allowProjectOpen && CanRead
        && (Node.Project.Reference.IsRemote || !string.IsNullOrEmpty(Node.Project.Reference.FilePath));
    public bool IsRoot => Node.Depth == 0;
    public double X => Node.X;
    public double Y => Node.Y;
    public string Source
    {
        get
        {
            var project = Node.Project;
            if (!string.IsNullOrWhiteSpace(project.LocalWorkingFile))
                return Text("VersionOverridesLocalWorking");
            if (project.ResolvedVersion is int version)
                return string.Format(Text("StableVersion"), version);

            var requested = project.Reference.Override?.Source ?? project.Reference.VersionSource;
            if (!project.IsUnavailable && project.Reference.IsRemote
                && requested is ProjectSpaceVersionSource.Working or ProjectSpaceVersionSource.LatestStableOrWorking)
                return Text("VersionOverridesRemoteWorking");

            return Text(project.Reference.IsRemote ? "ProjectSpace" : "LocalProject");
        }
    }
    public string NoticeLabel => Text("Notice");
    public string OpenTooltip => Text("Open");
    public static string Text(string key) => FlowBloxResourceUtil.GetLocalizedString(key, typeof(Resources.SubFlowView));
}
