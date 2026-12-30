using System.Windows;

namespace FlowBlox.UICore.ViewModels.PropertyView;

/// <summary>
/// Retains strongly typed control access for existing WPF editor callers.
/// </summary>
public sealed class WpfPropertyControlViewModel : PropertyControlViewModel
{
    public new FrameworkElement Control
    {
        get => (FrameworkElement)base.Control;
        set => base.Control = value;
    }
}
