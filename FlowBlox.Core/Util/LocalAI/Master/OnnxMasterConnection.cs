namespace FlowBlox.Core.Util.LocalAI.Master;

internal sealed class OnnxMasterConnection
{
    internal required string Endpoint { get; init; }
    internal required string AccessToken { get; init; }
    internal OnnxMasterServer? OwnedServer { get; init; }
}
