using FlowBlox.Integrations;
using FlowBlox.Integrations.Models;

namespace FlowBlox.WebServer.Services;

/// <summary>
/// Polls PHP from inside the existing WebServer host; transport retries never repeat command processing.
/// </summary>
public sealed class SpeechQueueWorker(
    SpeechConnectionService connection,
    SpeechCommandService commands,
    ILogger<SpeechQueueWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await connection.WaitUntilConfiguredAsync(stoppingToken);
                if (!await connection.IsAvailableAsync(stoppingToken))
                {
                    connection.Connected = false;
                    await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
                    continue;
                }
                var client = connection.CreateClient();
                var response = await client.PollAsync(stoppingToken);
                connection.Connected = true;
                connection.LastErrorCode = null;
                if (response.Job == null)
                    continue;
                var job = response.Job;
                using var culture = new SpeechCultureScope(job.Payload.Locale);
                SkillResult result;
                try
                {
                    result = await commands.ProcessAsync(job, stoppingToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogWarning("Speech job {JobId} failed ({ExceptionType}).", job.Id, exception.GetType().Name);
                    result = new SkillResult { Kind = "error", MessageCode = "ExecutionFailed" };
                }
                for (var attempt = 0; attempt < 3; attempt++)
                {
                    try
                    {
                        await client.CompleteAsync(job.Id, result, stoppingToken);
                        break;
                    }
                    catch (Exception exception) when (attempt < 2 && exception is HttpRequestException or TaskCanceledException)
                    {
                        await Task.Delay(TimeSpan.FromMilliseconds(300), stoppingToken);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception)
            {
                connection.Connected = false;
                connection.LastErrorCode = exception is SkillApiException api ? api.ErrorCode : "connection_failed";
                logger.LogWarning("Speech relay polling failed ({ExceptionType}).", exception.GetType().Name);
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
        connection.Connected = false;
    }
}
