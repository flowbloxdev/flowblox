using System;
using System.Threading.Tasks;
using Avalonia.Threading;
using FlowBlox.UICore.PopUp.Provider;
using FlowBlox.UICore.Shared.Interfaces;

namespace FlowBlox.AvaloniaDesktop.Services;

/// <summary>
/// Shows native Quick Starts for failures from the designer and separate runners.
/// </summary>
public sealed class ExecutionEnvironmentPrerequisiteQuickStartHost : IExecutionEnvironmentPrerequisiteQuickStartHost
{
    private readonly IComponentGuidanceService _guidance;

    public ExecutionEnvironmentPrerequisiteQuickStartHost(IComponentGuidanceService guidance)
    {
        _guidance = guidance;
    }

    public void Post(Action action) => Dispatcher.UIThread.Post(action);

    public async Task ShowAsync(IComponentPopupProvider provider)
    {
        await _guidance.ShowContentAsync(provider.CreateQuickStartContent());
    }
}
