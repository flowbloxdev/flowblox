namespace FlowBlox.Core.Models.QuickStarts;

/// <summary>
/// Complete localized guidance shared by desktop rendering and assistant tools.
/// </summary>
public sealed class QuickStartDefinition
{
    public QuickStartDefinition(
        Type targetType,
        string title,
        IReadOnlyList<QuickStartStep> steps,
        QuickStartDisplayMode displayMode = QuickStartDisplayMode.OnDemand,
        string? displayName = null,
        QuickStartMetadata? metadata = null)
    {
        TargetType = targetType;
        Title = title;
        DisplayName = displayName ?? title;
        DisplayMode = displayMode;
        Metadata = metadata ?? new QuickStartMetadata();
        Steps = steps ?? throw new ArgumentNullException(nameof(steps));
    }

    public Type TargetType { get; }
    public string Title { get; }
    public string DisplayName { get; }
    public QuickStartDisplayMode DisplayMode { get; }
    public QuickStartMetadata Metadata { get; }
    public IReadOnlyList<QuickStartStep> Steps { get; }
}
