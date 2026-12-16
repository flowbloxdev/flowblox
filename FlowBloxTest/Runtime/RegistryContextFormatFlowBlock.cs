using FlowBlox.Core.Models.FlowBlocks.TextOperations;
using FlowBlox.Core.Models.Runtime;

namespace FlowBloxTest.Runtime;

public sealed class RegistryContextFormatFlowBlock : FormatFlowBlock
{
    public int ExecutionCount { get; private set; }
    public int FinishCount { get; private set; }
    public Action? DuringFinish { get; set; }

    public override bool Execute(BaseRuntime runtime, object data)
    {
        ExecutionCount++;
        return base.Execute(runtime, data);
    }

    public override void RuntimeFinished(BaseRuntime runtime)
    {
        DuringFinish?.Invoke();
        FinishCount++;
        base.RuntimeFinished(runtime);
    }
}
