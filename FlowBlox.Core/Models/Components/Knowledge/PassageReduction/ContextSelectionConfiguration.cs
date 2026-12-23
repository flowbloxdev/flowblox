namespace FlowBlox.Core.Models.Components.Knowledge.PassageReduction;

/// <summary>
/// Supplies the source text, selection budget and relevance scorer used by a passage reducer.
/// </summary>
public sealed class ContextSelectionConfiguration
{
    public required string Text { get; init; }
    public required int TargetCharacters { get; init; }
    public string? SourceSeparator { get; init; }
    public int SourceHeaderLines { get; init; }

    /// <summary>
    /// Requests a synchronous relevance score for one passage. Attach the scorer for this selection.
    /// </summary>
    public event EventHandler<PassageScoreRequestedEventArgs>? PassageScoreRequested;

    /// <summary>
    /// Asks the current scorer to evaluate a passage. Returns null when no score is available.
    /// </summary>
    public double? RequestPassageScore(string passage)
    {
        var args = new PassageScoreRequestedEventArgs(passage);
        PassageScoreRequested?.Invoke(this, args);
        return args.Score;
    }
}
