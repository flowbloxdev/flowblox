namespace FlowBlox.Core.Models.FlowBlocks.AIRemote.Base;

public sealed class AITransportRetryEventArgs : EventArgs
{
    public int RetryCount { get; }
    public int MaxRetries { get; }

    public AITransportRetryEventArgs(int retryCount, int maxRetries)
    {
        RetryCount = retryCount;
        MaxRetries = maxRetries;
    }
}
