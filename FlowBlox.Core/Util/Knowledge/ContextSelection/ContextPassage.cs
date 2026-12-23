namespace FlowBlox.Core.Util.Knowledge.ContextSelection;

internal sealed class ContextPassage
{
    internal int SourceStart { get; init; }
    internal int WindowIndex { get; init; }
    internal int Start { get; init; }
    internal int Length { get; init; }
    internal double Score { get; set; }
    internal int HeaderStart { get; init; }
    internal int HeaderLength { get; init; }
}
