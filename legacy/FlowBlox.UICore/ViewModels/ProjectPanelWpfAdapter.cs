using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.Shared.Models;
using System.Windows;

namespace FlowBlox.UICore.ViewModels.ProjectPanel;

/// <summary>
/// Adapts the retained WPF canvas input to the shared graph controller.
/// </summary>
public sealed class ProjectPanelWpfViewModel : ProjectPanelViewModel
{
    public ProjectPanelWpfViewModel() : base(
        FlowBloxServiceLocator.Instance.GetService<IProjectPanelDialogs>(),
        text =>
        {
            Clipboard.SetText(text);
            return Task.CompletedTask;
        })
    {
    }

    public void SelectNodesInRectangle(Rect bounds) =>
        base.SelectNodesInRectangle(new GraphRect(bounds.X, bounds.Y, bounds.Width, bounds.Height));

    public FlowBlockNodeViewModel GetNodeAt(Point point) => base.GetNodeAt(ToGraph(point));

    public void MoveNodeToCanvasPosition(FlowBlockNodeViewModel node, Point point, double horizontalReserve, double verticalReserve) =>
        base.MoveNodeToCanvasPosition(node, ToGraph(point), horizontalReserve, verticalReserve);

    public void CommitNodeMove(
        FlowBlockNodeViewModel node,
        System.Drawing.Point from,
        System.Drawing.Point to,
        IReadOnlyDictionary<FlowBlockNodeViewModel, Point> startPositions) =>
        base.CommitNodeMove(node, from, to, startPositions.ToDictionary(item => item.Key, item => ToGraph(item.Value)));

    public bool CanCreateFlowBlockFromDrop(IDataObject data) => CanCreateFlowBlock(ResolveDraggedType(data));

    public async void CreateFlowBlockFromDrop(IDataObject data, Point point, double horizontalReserve, double verticalReserve) =>
        await CreateFlowBlockAsync(ResolveDraggedType(data), ToGraph(point), horizontalReserve, verticalReserve);

    private static GraphPoint ToGraph(Point point) => new(point.X, point.Y);

    public new Point GetSnappedNodePosition(FlowBlockNodeViewModel node, double x, double y)
    {
        var point = base.GetSnappedNodePosition(node, x, y);
        return new Point(point.X, point.Y);
    }

    private static Type ResolveDraggedType(IDataObject data)
    {
        var format = FlowBloxFlowBlockDragDropFormats.FlowBlockType;
        if (data?.GetDataPresent(format) != true)
            return null;

        var value = data.GetData(format);
        var typeName = value as string;
        if (value is System.IO.MemoryStream stream)
            typeName = System.Text.Encoding.Unicode.GetString(stream.ToArray()).TrimEnd('\0');
        if (string.IsNullOrWhiteSpace(typeName))
            return null;

        return AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType(typeName, throwOnError: false))
            .FirstOrDefault(type => type != null && typeof(BaseFlowBlock).IsAssignableFrom(type));
    }
}
