namespace FlowBlox.Core.Models.QuickStarts;

/// <summary>
/// Per-user automatic visibility. Explicit opening remains available when this flag is false.
/// </summary>
public sealed class QuickStartMetadata
{
    public bool Visible { get; set; } = true;
}
