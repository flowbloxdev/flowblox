using FlowBlox.Core.Models.Components.Knowledge.PassageReduction;
using FlowBlox.Core.Models.Runtime;

namespace FlowBloxTest.FlowBlocks.AI.Master;

internal sealed class SyntheticPassageReducer : PassageReducer
{
    internal BaseRuntime? ObservedRuntime { get; private set; }
    internal double?[] ObservedScores { get; private set; } = [];

    public override string Reduce(ContextSelectionConfiguration configuration, BaseRuntime runtime)
    {
        ObservedRuntime = runtime;
        ObservedScores = [configuration.RequestPassageScore("excerpt"), configuration.RequestPassageScore("unscorable")];
        return configuration.Text.Replace(" repeated text", string.Empty, StringComparison.Ordinal);
    }
}
