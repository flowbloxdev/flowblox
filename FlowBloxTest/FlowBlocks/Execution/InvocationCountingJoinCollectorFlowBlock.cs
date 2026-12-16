using FlowBlox.Core.Models.FlowBlocks.TextOperations;
using FlowBlox.Core.Models.Runtime;

namespace FlowBloxTest.FlowBlocks.Execution;

public class InvocationCountingJoinCollectorFlowBlock : JoinCollectorFlowBlock
{
    public int InputInvocationCount { get; private set; }

    public override bool Execute(BaseRuntime runtime, object data)
    {
        InputInvocationCount++;
        return base.Execute(runtime, data);
    }
}
