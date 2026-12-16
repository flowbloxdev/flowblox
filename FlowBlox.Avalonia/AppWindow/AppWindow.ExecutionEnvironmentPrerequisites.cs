using System.Collections.Generic;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.UICore.PopUp.Provider;

namespace FlowBlox.AppWindow;

public partial class AppWindow
{
    internal void AttachRuntimeSetupGuidance(BaseRuntime runtime)
    {
        runtime.ExecutionEnvironmentPrerequisiteFailed += Runtime_ExecutionEnvironmentPrerequisiteFailed;
        runtime.Finish += Runtime_DetachExecutionEnvironmentPrerequisiteGuidance;
    }

    internal void RequestSetupGuidance(
        object execution,
        IEnumerable<ExecutionEnvironmentPrerequisiteFailure> failures)
    {
        FlowBloxServiceLocator.Instance.GetService<IQuickStartViewService>()
            ?.RequestSetupGuidance(execution, failures);
    }

    private void Runtime_ExecutionEnvironmentPrerequisiteFailed(BaseRuntime runtime, ExecutionEnvironmentPrerequisiteFailure failure)
    {
        RequestSetupGuidance(runtime, [failure]);
    }

    private void Runtime_DetachExecutionEnvironmentPrerequisiteGuidance(object result)
    {
        if (result is BaseRuntime runtime)
        {
            runtime.ExecutionEnvironmentPrerequisiteFailed -= Runtime_ExecutionEnvironmentPrerequisiteFailed;
            runtime.Finish -= Runtime_DetachExecutionEnvironmentPrerequisiteGuidance;
        }
    }

    private void Execution_Completed(ProjectExecutionEntry entry)
    {
        RequestSetupGuidance(entry, entry.Response?.ExecutionEnvironmentPrerequisiteFailures);
    }
}
