using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;

namespace FlowBlox.UICore.Shared.Interfaces;

public interface IExtensionDialogs
{
    Task ManageAsync(string token, FbUserData user);
    Task<bool> CreateAsync(string token);
    Task<bool> CreateVersionAsync(string token, FbExtensionResult extension);
}
