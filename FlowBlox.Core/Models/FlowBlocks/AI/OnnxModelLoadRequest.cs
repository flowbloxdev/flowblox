namespace FlowBlox.Core.Models.FlowBlocks.AI;

internal sealed class OnnxModelLoadRequest
{
    public int SenderProcessId { get; set; }
    public int LoadingProcessId { get; set; }
    public string ModelFolder { get; set; } = string.Empty;
}
