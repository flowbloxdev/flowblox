namespace FlowBlox.Core.Util.Knowledge.Retrieval;

internal sealed class KnowledgeSearchPassage
{
    internal required KnowledgeSearchChunk Match { get; init; }
    internal required string Text { get; init; }
    internal int FirstIndex { get; init; }
    internal int LastIndex { get; init; }
    internal double RankScore { get; set; }
}
