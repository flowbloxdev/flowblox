namespace FlowBlox.Core.Models.Components.Knowledge.PassageReduction;

internal sealed class PassageScoring(ContextSelectionConfiguration configuration)
{
    internal int RequestCount { get; private set; }

    internal double? Evaluate(string passage)
    {
        RequestCount++;
        return configuration.RequestPassageScore(passage);
    }
}
