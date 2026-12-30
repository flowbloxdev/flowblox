using FlowBlox.Core.Util.Resources;

namespace FlowBlox.UICore.SubFlows;

public sealed class SubFlowNodeViewModel
{
    public SubFlowGraphNode Node { get; }
    public SubFlowNodeViewModel(SubFlowGraphNode node) => Node = node;
    public string Name => string.IsNullOrWhiteSpace(Node.Project.Name) ? Text("Unavailable") : Node.Project.Name;
    public string Description => Node.Project.IsUnavailable ? Text("Unavailable") : Node.Project.Description;
    public bool CanRead => !Node.Project.IsUnavailable;
    public bool CanOpen => CanRead && (Node.Project.Reference.IsRemote || !string.IsNullOrEmpty(Node.Project.Reference.FilePath));
    public bool IsRoot => Node.Depth == 0;
    public double X => Node.X;
    public double Y => Node.Y;
    public string Source => Node.Project.Reference.Version is int version
        ? string.Format(Text("StableVersion"), version)
        : Text(Node.Project.Reference.IsRemote ? "ProjectSpace" : "LocalProject");
    public string NoticeLabel => Text("Notice");
    public string OpenTooltip => Text("Open");
    public static string Text(string key) => FlowBloxResourceUtil.GetLocalizedString(key, typeof(Shared.Resources.SubFlowTexts));
}
