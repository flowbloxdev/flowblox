namespace FlowBlox.Core.Models.FlowBlocks.AI;

internal sealed class FlowBloxRuntimeModelAccess : IDisposable
{
    private readonly object? _gate;

    internal FlowBloxRuntimeModelAccess(object? gate)
    {
        _gate = gate;
        if (gate != null)
            Monitor.Enter(gate);
    }

    public void Dispose()
    {
        if (_gate != null)
            Monitor.Exit(_gate);
    }
}
