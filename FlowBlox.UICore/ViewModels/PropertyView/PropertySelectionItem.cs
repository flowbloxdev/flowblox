using FlowBlox.Core.Attributes;

namespace FlowBlox.UICore.Avalonia.ViewModels.PropertyView;

/// <summary>
/// Keeps the display text separate from the original typed selection value.
/// </summary>
public sealed class PropertySelectionItem(string display, object? value, string? group = null, UIIconDefinition groupIcon = default)
{
    public string Display { get; } = display;
    public object? Value { get; } = value;
    public string? Group { get; } = group;
    public UIIconDefinition GroupIcon { get; } = groupIcon;

    public override string ToString() => Display;
}
