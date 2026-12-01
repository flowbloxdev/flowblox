using FlowBlox.Core.Util.Updates;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FlowBlox.AvaloniaDesktop.Services.Updates;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed class UpdateShutdownScenarioService : IUpdateShutdownService
{
    public List<UpdateShutdownTarget> Targets { get; } = new();

    public int StopCalls { get; private set; }

    public int GetTargetsCalls { get; private set; }

    public bool FailStop { get; set; }

    public IReadOnlyList<UpdateShutdownTarget> GetTargets()
    {
        GetTargetsCalls++;
        return Targets.ToArray();
    }

    public Task StopAsync(IReadOnlyList<UpdateShutdownTarget> targets)
    {
        StopCalls++;
        if (FailStop)
            throw new InvalidOperationException("Synthetic service could not be stopped.");

        Targets.Clear();
        return Task.CompletedTask;
    }
}
