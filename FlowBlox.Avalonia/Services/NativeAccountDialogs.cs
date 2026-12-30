using System;
using System.Threading.Tasks;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.UICore.Avalonia.Views;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.Shared.Models;

namespace FlowBlox.AvaloniaDesktop.Services;

public sealed class NativeAccountDialogs(IOwnerService owners) : IAccountDialogs
{
    public async Task<AccountLoginResult> LoginAsync(string apiUrl)
    {
        var dialog = new LoginWindow(apiUrl);
        if (!await NativeDialogHost.ShowAsync(dialog, owners) || dialog.Tag is not ValueTuple<string, FbUserData> login)
            return null;
        return new AccountLoginResult { Token = login.Item1, User = login.Item2 };
    }

    public Task<bool> RegisterAsync(string apiUrl) =>
        NativeDialogHost.ShowAsync(new RegistrationWindow(apiUrl), owners);

    public Task<bool> EditUserAsync(FlowBloxWebApiService service, string token, FbUserData user) =>
        NativeDialogHost.ShowAsync(new EditUserPropertiesWindow(service, token, user), owners);
}
