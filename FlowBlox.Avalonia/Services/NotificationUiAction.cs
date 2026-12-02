using System.Windows.Input;

namespace FlowBlox.AvaloniaDesktop.Services;

public sealed class NotificationUiAction
{
    public string Id { get; set; }
    public string Text { get; set; }
    public ICommand Command { get; set; }
}
