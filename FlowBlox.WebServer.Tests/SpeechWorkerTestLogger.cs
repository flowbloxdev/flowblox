using FlowBlox.WebServer.Services;
using Microsoft.Extensions.Logging;

namespace FlowBlox.WebServer.Tests;

internal sealed class SpeechWorkerTestLogger : ILogger<SpeechQueueWorker>
{
    public List<LogLevel> Levels { get; } = new();
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        Levels.Add(logLevel);
    }
}
