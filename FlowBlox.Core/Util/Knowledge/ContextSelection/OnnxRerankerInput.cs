namespace FlowBlox.Core.Util.Knowledge.ContextSelection;

internal sealed class OnnxRerankerInput
{
    internal required long[] InputIds { get; init; }
    internal required long[] AttentionMask { get; init; }
    internal long[]? TokenTypeIds { get; init; }
}
