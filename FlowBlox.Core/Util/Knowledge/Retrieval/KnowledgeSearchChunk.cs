namespace FlowBlox.Core.Util.Knowledge.Retrieval;

internal sealed class KnowledgeSearchChunk
{
    internal required string SourceId { get; init; }
    internal required string Title { get; init; }
    internal required string Text { get; init; }
    internal int Index { get; init; }
    internal double Similarity { get; init; }
    internal bool IsCandidate { get; init; } = true;
}
