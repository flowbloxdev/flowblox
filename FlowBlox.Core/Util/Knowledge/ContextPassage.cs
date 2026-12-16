namespace FlowBlox.Core.Util.Knowledge;

internal sealed class ContextPassage
{
    internal int Start { get; init; }
    internal int Length { get; init; }
    internal double Score { get; init; }
    internal int HeaderStart { get; init; }
    internal int HeaderLength { get; init; }
}
