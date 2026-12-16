namespace FlowBlox.Core.Util.LocalAI.Master;

internal sealed class OnnxModelEntry
{
    internal required string Key { get; init; }
    internal required string Folder { get; init; }
    internal required OnnxModelKind Kind { get; init; }
    internal required IDisposable Model { get; init; }
    internal string InstanceId { get; } = Guid.NewGuid().ToString("N");
}
