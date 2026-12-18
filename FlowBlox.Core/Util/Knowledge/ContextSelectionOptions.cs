using FlowBlox.Core.Enums;

namespace FlowBlox.Core.Util.Knowledge;

internal sealed class ContextSelectionOptions
{
    public ContextSelectionStrategy Strategy { get; init; } = ContextSelectionStrategy.SourceCoverage;
    public int TargetCharacters { get; init; } = 16000;
    public int ContextWindowTokens { get; init; } = 1024;
    public string? SourceSeparator { get; init; }
    public int SourceHeaderLines { get; init; }
    public double? MinimumScore { get; init; }
}
