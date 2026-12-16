namespace FlowBlox.Core.Models.FlowBlocks.AI.Tokenizer;

internal sealed class OnnxEncodedWindow
{
    internal OnnxEncodedWindow(
        long[] inputIds,
        long[] attentionMask,
        long[] tokenTypeIds,
        int contextStartIndex,
        int contextTokenOffset,
        int contextTokenCount)
    {
        InputIds = inputIds;
        AttentionMask = attentionMask;
        TokenTypeIds = tokenTypeIds;
        ContextStartIndex = contextStartIndex;
        ContextTokenOffset = contextTokenOffset;
        ContextTokenCount = contextTokenCount;
    }

    internal long[] InputIds { get; }
    internal long[] AttentionMask { get; }
    internal long[] TokenTypeIds { get; }
    internal int ContextStartIndex { get; }
    internal int ContextTokenOffset { get; }
    internal int ContextTokenCount { get; }
}
