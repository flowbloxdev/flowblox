namespace FlowBlox.Core.Util.Knowledge;

internal sealed class RepeatedPassageOptions
{
    public const int DefaultMinimumSourceCount = 5;
    public const double DefaultMinimumSourceShare = 0.05;
    public const double DefaultMinimumPassageBudgetShare = 0.50;
    public const double DefaultMaximumRemovalScore = 0.10;
    public const double DefaultMaximumRemovedBudgetShare = 0.25;

    public int MinimumSourceCount { get; init; } = DefaultMinimumSourceCount;
    public double MinimumSourceShare { get; init; } = DefaultMinimumSourceShare;
    public double MinimumPassageBudgetShare { get; init; } = DefaultMinimumPassageBudgetShare;
    public double MaximumRemovalScore { get; init; } = DefaultMaximumRemovalScore;
    public double MaximumRemovedBudgetShare { get; init; } = DefaultMaximumRemovedBudgetShare;

    internal int RequiredSourceCount(int sourceCount) =>
        Math.Max(MinimumSourceCount, (int)Math.Ceiling(MinimumSourceShare * sourceCount));

    // Scale the threshold to the average budget per source. The selector allocates the output independently.
    internal int MinimumPassageCharacters(int targetCharacters, int sourceCount) =>
        Math.Max(1, (int)Math.Ceiling(MinimumPassageBudgetShare * targetCharacters / sourceCount));

    internal int RemovalBudget(int targetCharacters) =>
        (int)Math.Floor(MaximumRemovedBudgetShare * targetCharacters);
}
