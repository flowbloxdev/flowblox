using System.Threading.Tasks;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.UICore.Avalonia.Views;
using FlowBlox.UICore.Shared.Interfaces;

namespace FlowBlox.AvaloniaDesktop.Services;

public sealed class NativeExtensionDialogs(IOwnerService owners) : IExtensionDialogs
{
    public async Task ManageAsync(string token, FbUserData user) =>
        await NativeDialogHost.ShowAsync(new ManageUserExtensionsWindow(token, user), owners);

    public Task<bool> CreateAsync(string token) => NativeDialogHost.ShowAsync(new CreateExtensionWindow(token), owners);
    public Task<bool> CreateVersionAsync(string token, FbExtensionResult extension) =>
        NativeDialogHost.ShowAsync(new CreateExtensionVersionWindow(token, extension), owners);
}
