namespace FlowBlox.Core.Util.Knowledge;

internal sealed class ContextSelectionResult
{
    internal required string Text { get; init; }
    internal int CandidateCount { get; init; }
    internal int EvaluatedWindowCount { get; init; }
    internal int PassingCandidateCount { get; init; }
}
