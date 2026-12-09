using System.Diagnostics;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Integrations;
using FlowBlox.Integrations.Models;

namespace FlowBlox.WebServer.Services;

/// <summary>
/// Observes the runner for two seconds without waiting for long-running flow completion.
/// </summary>
public static class SpeechLaunchPhase
{
    public static readonly TimeSpan Duration = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan ReplyReserve = TimeSpan.FromSeconds(1);

    public static async Task<SkillResult> ObserveAsync(
        ProjectExecutionEntry execution,
        ProjectExecutions executions,
        CancellationToken cancellationToken)
    {
        var clock = Stopwatch.StartNew();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            executions.Refresh();
            var current = executions.GetAll().SingleOrDefault(item => item.Id == execution.Id);
            if (current == null)
                return Result("error", execution.Id, "LaunchUnconfirmed");
            if (!string.IsNullOrEmpty(current.LaunchError) || current.Response?.Success == false)
                return Result("error", execution.Id, "LaunchFailed");
            if (current.Response?.Success == true)
                return Result("started", execution.Id, "Started");
            if (clock.Elapsed >= Duration)
            {
                return executions.CanTerminate(current)
                    ? Result("started", execution.Id, "Started")
                    : Result("error", execution.Id, "LaunchUnconfirmed");
            }
            var remaining = Duration - clock.Elapsed;
            if (remaining <= TimeSpan.Zero)
                continue;
            await Task.Delay(
                remaining < TimeSpan.FromMilliseconds(100) ? remaining : TimeSpan.FromMilliseconds(100),
                cancellationToken);
        }
    }

    private static SkillResult Result(string kind, Guid executionId, string message) => new()
    {
        Kind = kind,
        ExecutionId = executionId.ToString(),
        MessageCode = message
    };
}