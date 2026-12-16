namespace FlowBloxTest.FlowBlocks.AI.Master;

internal sealed class SyntheticOnnxModel : IDisposable
{
    internal int CreationProcessId { get; } = Environment.ProcessId;
    internal int DisposeCount { get; private set; }
    public void Dispose() => DisposeCount++;
}
