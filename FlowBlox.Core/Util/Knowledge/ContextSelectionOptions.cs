using FlowBlox.Core.Enums;

namespace FlowBlox.Core.Util.Knowledge;

internal sealed class ContextSelectionOptions
{
    public const int DefaultContextWindowTokens = 384;
    public const int DefaultTargetCharacters = 92000;

    public ContextSelectionStrategy Strategy { get; init; } = ContextSelectionStrategy.SourceCoverage;
    public int TargetCharacters { get; init; } = DefaultTargetCharacters;
    public int ContextWindowTokens { get; init; } = DefaultContextWindowTokens;
    public string? SourceSeparator { get; init; }
    public int SourceHeaderLines { get; init; }
    public double? MinimumScore { get; init; }
    public RepeatedPassageOptions? RepeatedPassages { get; init; }
}
