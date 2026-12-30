using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace FlowBlox.UICore.Avalonia.Views;

/// <summary>
/// Renders the shared annotation schema using native editor DataTemplates.
/// </summary>
public partial class PropertyView : UserControl
{
    public PropertyView() => AvaloniaXamlLoader.Load(this);
}
