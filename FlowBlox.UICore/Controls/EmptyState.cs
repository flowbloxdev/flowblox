using Avalonia;
using Avalonia.Controls.Primitives;

namespace FlowBlox.UICore.Avalonia.Controls;

/// <summary>
/// Shared non-interactive empty message with the original muted icon and wrapping text.
/// </summary>
public sealed class EmptyState : TemplatedControl
{
    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<EmptyState, string?>(nameof(Text));

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }
}
