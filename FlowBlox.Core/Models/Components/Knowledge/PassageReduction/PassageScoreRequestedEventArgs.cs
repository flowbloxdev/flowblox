namespace FlowBlox.Core.Models.Components.Knowledge.PassageReduction;

public sealed class PassageScoreRequestedEventArgs(string passage) : EventArgs
{
    public string Passage { get; } = passage;

    /// <summary>
    /// The relevance score, or null if the whole excerpt cannot be evaluated safely.
    /// </summary>
    public double? Score { get; set; }
}
