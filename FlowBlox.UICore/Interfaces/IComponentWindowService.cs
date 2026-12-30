using Avalonia.Controls;

namespace FlowBlox.UICore.Avalonia;

/// <summary>
/// Opens a custom Avalonia component window using the active workspace owner.
/// </summary>
public interface IComponentWindowService
{
    Task<bool> ShowAsync(Window window);
}
