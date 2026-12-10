namespace FlowBlox.Core.Models.FlowBlocks.AI;

internal sealed class FlowBloxRuntimeModelRegistration
{
    internal required object Owner { get; init; }
    internal required string Folder { get; init; }
    internal required Action Evict { get; init; }
}
