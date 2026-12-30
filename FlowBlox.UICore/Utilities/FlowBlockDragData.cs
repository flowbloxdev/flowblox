using Avalonia.Input;
using FlowBlox.Core.Models.FlowBlocks.Base;

namespace FlowBlox.UICore.Avalonia.Utilities;

/// <summary>
/// Carries a FlowBlock type name across native and temporarily retained WPF drop targets.
/// </summary>
public static class FlowBlockDragData
{
    public static DataFormat<string> Format { get; } =
        DataFormat.CreateStringPlatformFormat(FlowBloxFlowBlockDragDropFormats.FlowBlockType);

    public static DataTransfer Create(Type type)
    {
        if (!typeof(BaseFlowBlock).IsAssignableFrom(type) || type.IsAbstract)
            throw new ArgumentException("A concrete FlowBlock type is required.", nameof(type));

        var data = new DataTransfer();
        data.Add(DataTransferItem.Create(Format, type.FullName!));
        return data;
    }
}
