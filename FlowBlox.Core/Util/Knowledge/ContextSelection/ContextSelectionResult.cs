namespace FlowBlox.Core.Util.Knowledge.ContextSelection;

internal sealed class ContextSelectionResult
{
    public required string Text { get; init; }
    public int CandidateCount { get; init; }
    public int ReusedScoreCount { get; init; }
    public int EvaluatedWindowCount { get; init; }
    public int RepeatedPassageEvaluationCount { get; set; }
    public int PassingCandidateCount { get; init; }
}
