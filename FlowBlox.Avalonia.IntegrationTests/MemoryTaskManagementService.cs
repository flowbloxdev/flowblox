using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FlowBlox.Core.TaskManagement;
using Newtonsoft.Json;

namespace FlowBlox.Avalonia.IntegrationTests;

/// <summary>
/// Isolates desktop task workflows from the operating system scheduler and runner process.
/// </summary>
internal sealed class MemoryTaskManagementService : ITaskManagementService
{
    public List<FlowBloxScheduledTask> Tasks { get; } = new();
    public int Runs { get; private set; }
    public int Stops { get; private set; }

    public Task<IReadOnlyList<FlowBloxScheduledTask>> GetTasksAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<FlowBloxScheduledTask>>(
            JsonConvert.DeserializeObject<List<FlowBloxScheduledTask>>(JsonConvert.SerializeObject(Tasks)));

    public Task CreateTaskAsync(FlowBloxScheduledTask task, CancellationToken cancellationToken = default)
    {
        Tasks.Add(task);
        return Task.CompletedTask;
    }

    public Task UpdateTaskAsync(FlowBloxScheduledTask task, CancellationToken cancellationToken = default)
    {
        Tasks.RemoveAll(item => item.TaskName == task.TaskName);
        Tasks.Add(task);
        return Task.CompletedTask;
    }

    public Task DeleteTaskAsync(string taskName, CancellationToken cancellationToken = default)
    {
        Tasks.RemoveAll(item => item.TaskName == taskName);
        return Task.CompletedTask;
    }

    public Task RunTaskAsync(string taskName, CancellationToken cancellationToken = default)
    {
        Tasks.Single(item => item.TaskName == taskName).IsRunning = true;
        Runs++;
        return Task.CompletedTask;
    }

    public Task StopTaskAsync(string taskName, CancellationToken cancellationToken = default)
    {
        Tasks.Single(item => item.TaskName == taskName).IsRunning = false;
        Stops++;
        return Task.CompletedTask;
    }

    public Task<bool> IsTaskRunningAsync(string taskName, CancellationToken cancellationToken = default) =>
        Task.FromResult(Tasks.Single(item => item.TaskName == taskName).IsRunning);

    public Task EnableTaskAsync(string taskName, CancellationToken cancellationToken = default)
    {
        Tasks.Single(item => item.TaskName == taskName).IsEnabled = true;
        return Task.CompletedTask;
    }

    public Task DisableTaskAsync(string taskName, CancellationToken cancellationToken = default)
    {
        Tasks.Single(item => item.TaskName == taskName).IsEnabled = false;
        return Task.CompletedTask;
    }
}
