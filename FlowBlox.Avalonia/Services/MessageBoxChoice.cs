using Avalonia.Media;

namespace FlowBlox.AvaloniaDesktop.Services;

public sealed class MessageBoxChoice
{
    public string Id { get; set; }
    public string Text { get; set; }
    public IImage Icon { get; set; }
    public bool IsDefault { get; set; }
}
