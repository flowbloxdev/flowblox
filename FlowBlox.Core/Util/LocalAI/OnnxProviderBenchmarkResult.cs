using FlowBlox.Core.Models.FlowBlocks.AI;

namespace FlowBlox.Core.Util.LocalAI;

public sealed class OnnxProviderBenchmarkResult
{
    public AiExecutionProviders Provider { get; init; }
    public TimeSpan ClassificationElapsed { get; init; }
    public TimeSpan GenerationElapsed { get; init; }
    public TimeSpan Elapsed => ClassificationElapsed + GenerationElapsed;
    public bool TimedOut { get; init; }
    public string? Error { get; init; }
    public string? ErrorDetails { get; init; }
    public bool Succeeded => !TimedOut && Error == null;
}
