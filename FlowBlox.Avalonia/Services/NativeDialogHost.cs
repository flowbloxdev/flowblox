using System.Threading.Tasks;
using Avalonia.Controls;

namespace FlowBlox.AvaloniaDesktop.Services;

/// <summary>
/// Opens native modal dialogs with the nearest visible owner and consistent positioning.
/// </summary>
internal static class NativeDialogHost
{
    public static Task<bool> ShowAsync(Window dialog) => ShowAsync(dialog,
        FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<IOwnerService>());

    public static async Task<bool> ShowAsync(Window dialog, IOwnerService owners)
    {
        var owner = owners.GetCurrentOwner();
        dialog.Icon = owner.Icon;
        dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        return await dialog.ShowDialog<bool>(owner);
    }
}
