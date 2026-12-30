using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.UICore.Shared.Models;

namespace FlowBlox.UICore.Shared.Interfaces;

public interface IAccountDialogs
{
    Task<AccountLoginResult> LoginAsync(string apiUrl);
    Task<bool> RegisterAsync(string apiUrl);
    Task<bool> EditUserAsync(FlowBloxWebApiService service, string token, FbUserData user);
}
