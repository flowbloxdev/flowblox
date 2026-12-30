using Avalonia;
using Avalonia.Controls.Primitives;

namespace FlowBlox.UICore.Avalonia.Controls;

/// <summary>
/// Shared LightBlue title and description surface for native dialogs.
/// </summary>
public sealed class DialogHeader : TemplatedControl
{
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<DialogHeader, string?>(nameof(Title));

    public static readonly StyledProperty<string?> DescriptionProperty =
        AvaloniaProperty.Register<DialogHeader, string?>(nameof(Description));

    public static readonly StyledProperty<string?> IconResourceProperty =
        AvaloniaProperty.Register<DialogHeader, string?>(nameof(IconResource));

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string? Description
    {
        get => GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public string? IconResource
    {
        get => GetValue(IconResourceProperty);
        set => SetValue(IconResourceProperty, value);
    }
}
