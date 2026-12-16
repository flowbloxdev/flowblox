namespace FlowBlox.Core.Models.FlowBlocks.SequenceFlow.ExecuteProject;

internal sealed class ChildProjectExecutionException(string message, string details) : Exception(message)
{
    // Keep the original exception text when the runner serializes this diagnostic again.
    public override string ToString() => details;
}
