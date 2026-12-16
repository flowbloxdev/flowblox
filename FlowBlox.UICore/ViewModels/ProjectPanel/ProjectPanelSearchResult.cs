namespace FlowBlox.UICore.ViewModels.ProjectPanel;

public sealed class ProjectPanelSearchResult
{
    public ProjectPanelSearchResult(FlowBlockNodeViewModel node, FlowBlockRenderRowViewModel row, int rowIndex)
    {
        Node = node;
        Row = row;
        RowIndex = rowIndex;
    }

    public FlowBlockNodeViewModel Node { get; }
    public FlowBlockRenderRowViewModel Row { get; }
    public int RowIndex { get; }
}
