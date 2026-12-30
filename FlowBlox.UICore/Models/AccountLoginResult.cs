using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;

namespace FlowBlox.UICore.Shared.Models;

public sealed class AccountLoginResult
{
    public string Token { get; init; }
    public FbUserData User { get; init; }
}
