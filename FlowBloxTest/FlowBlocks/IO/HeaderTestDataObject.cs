using FlowBlox.Core.Models.Components.IO;

namespace FlowBloxTest.FlowBlocks.IO;

internal sealed class HeaderTestDataObject : DataObjectBase
{
    public override byte[] Content { get; set; } = Array.Empty<byte>();

    public override bool CanRead() => Content != null;
}
