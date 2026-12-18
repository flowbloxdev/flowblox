#nullable enable

using FlowBlox.Core.Models.FlowBlocks.AI;

namespace FlowBlox.AvaloniaDesktop.Views;

internal sealed class OnnxBenchmarkProviderCard
{
    public AiExecutionProviders Provider { get; init; }
    public required string Status { get; init; }
    public string? ErrorDetails { get; init; }
    public string? Timings { get; init; }
    public bool CanSelect => Timings != null;
    public bool IsRecommended { get; init; }
    public bool IsRunning { get; init; }
    public bool HasFailed => ErrorDetails != null;
    public string RecommendationLabel => OnnxBenchmarkWindow.Text("RecommendedBadge");
    public string FailureLabel => OnnxBenchmarkWindow.Text("NotWorkingBadge");
    public string ErrorDetailsLabel => OnnxBenchmarkWindow.Text("ErrorDetails");
}
