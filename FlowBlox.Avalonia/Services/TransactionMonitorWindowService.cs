using Avalonia.Controls;
using FlowBlox.UICore.Avalonia.Views;
using FlowBlox.UICore.Shared.Interfaces;

namespace FlowBlox.AvaloniaDesktop.Services;

public sealed class TransactionMonitorWindowService(IOwnerService owners) : ITransactionMonitorWindowService
{
    private TransactionMonitorWindow _window;

    public void Show()
    {
        if (_window == null)
        {
            _window = new TransactionMonitorWindow();
            _window.Closed += (_, _) => _window = null;
            var owner = owners.GetCurrentOwner();
            _window.Icon = owner.Icon;
            _window.Show(owner);
        }
        if (_window.WindowState == WindowState.Minimized)
            _window.WindowState = WindowState.Normal;
        _window.Activate();
    }
}
