namespace FlowBlox.Core.Util.LocalAI.Master;

internal sealed class OnnxWireRequest
{
    public int Version { get; set; } = 1;
    public string AccessToken { get; set; } = string.Empty;
    public int ClientProcessId { get; set; } = Environment.ProcessId;
    public OnnxInferenceRequest Request { get; set; } = new();
}
