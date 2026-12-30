using FlowBlox.Core.Attributes;

namespace FlowBlox.UICore.Shared.Models;

/// <summary>
/// Retains typed enum identity and its annotation-defined group presentation.
/// </summary>
public sealed class EnumerationChoice(string display, Enum value, string group, UIIconDefinition icon)
{
    public string Display { get; } = display;
    public Enum Value { get; } = value;
    public string Group { get; } = group;
    public UIIconDefinition GroupIcon { get; } = icon;
}
