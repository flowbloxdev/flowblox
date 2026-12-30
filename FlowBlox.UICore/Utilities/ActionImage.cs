using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.MarkupExtensions;

namespace FlowBlox.UICore.Avalonia.Utilities;

/// <summary>
/// Creates separate visual instances backed by the shared SVG image resources.
/// </summary>
public sealed class ActionImage : Image
{
    public static readonly StyledProperty<string?> ResourceKeyProperty =
        AvaloniaProperty.Register<ActionImage, string?>(nameof(ResourceKey));

    public string? ResourceKey
    {
        get => GetValue(ResourceKeyProperty);
        set => SetValue(ResourceKeyProperty, value);
    }

    static ActionImage()
    {
        WidthProperty.OverrideDefaultValue<ActionImage>(16);
        HeightProperty.OverrideDefaultValue<ActionImage>(16);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ResourceKeyProperty)
            return;

        if (string.IsNullOrEmpty(ResourceKey))
            ClearValue(SourceProperty);
        else
            this[!SourceProperty] = new DynamicResourceExtension(ResourceKey);
    }

    public static Image Create(string resourceKey, double size = 16) => new()
    {
        Width = size,
        Height = size,
        [!Image.SourceProperty] = new DynamicResourceExtension(resourceKey)
    };
}
