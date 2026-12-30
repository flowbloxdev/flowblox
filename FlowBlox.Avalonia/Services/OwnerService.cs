using Avalonia.Controls;
using System.Linq;

namespace FlowBlox.AvaloniaDesktop.Services;

public sealed class OwnerService : IOwnerService
{
    public Window GetCurrentOwner()
    {
        Window owner = global::FlowBlox.AppWindow.AppWindow.Instance;
        while (owner.OwnedWindows.LastOrDefault(window => window.IsVisible) is Window child)
            owner = child;
        return owner;
    }
}
