using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.Runtime;

namespace FlowBloxTest.Runtime;

public sealed class RegistryContextStartFlowBlock : StartFlowBlock
{
    public Action? DuringInitialization { get; set; }
    public Action? DuringExecution { get; set; }
    public Action? DuringFinish { get; set; }

    public override void RuntimeStarted(BaseRuntime runtime)
    {
        base.RuntimeStarted(runtime);
        DuringInitialization?.Invoke();
    }

    public override bool Execute(BaseRuntime runtime, object data)
    {
        return Invoke(runtime, data, () =>
        {
            DuringExecution?.Invoke();
            ExecuteNextFlowBlocks(runtime);
        });
    }

    public override void RuntimeFinished(BaseRuntime runtime)
    {
        DuringFinish?.Invoke();
        base.RuntimeFinished(runtime);
    }
}
