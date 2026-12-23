namespace FlowBlox.Core.Attributes;

/// <summary>
/// Optional state shown next to a combo box selection.
/// </summary>
public sealed class FlowBloxComboBoxStatus
{
    public FlowBloxComboBoxStatus(string message, UIIconDefinition icon = default)
    {
        Message = message;
        Icon = icon;
    }

    public string Message { get; }
    public UIIconDefinition Icon { get; }
}
