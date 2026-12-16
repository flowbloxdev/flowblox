namespace FlowBlox.Core.Util.Knowledge;

internal sealed class ContextSelectionOptions
{
    internal int TargetCharacters { get; init; } = 16000;
    internal int ContextWindowTokens { get; init; } = 1024;
    internal string? SourceSeparator { get; init; }
    internal int SourceHeaderLines { get; init; }
    internal double? MinimumScore { get; init; }
}
