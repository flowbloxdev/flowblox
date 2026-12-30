using FlowBlox.Core.Attributes;

namespace FlowBlox.Avalonia.IntegrationTests;

/// <summary>
/// Defines synthetic submenu choices independent of production enum contents.
/// </summary>
public enum NativePropertyGroupedChoice
{
    [FlowBloxEnumerationGroup("First group")]
    Alpha,
    [FlowBloxEnumerationGroup("First group")]
    Beta,
    [FlowBloxEnumerationGroup("Second group")]
    Gamma
}
