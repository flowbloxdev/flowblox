using FlowBlox.AIAssistant.Models;
using FlowBlox.AIAssistant.Tools;
using Newtonsoft.Json.Linq;

namespace FlowBloxTest.Services;

internal sealed class ProjectWriteToolApi : IFlowBloxAIToolApi
{
    public bool EmitsWrites { get; set; } = true;
    public bool Cancels { get; set; }
    public bool Succeeds { get; set; } = true;
    public event EventHandler? ProjectWriteObserved;
    public int ObserverCount => ProjectWriteObserved?.GetInvocationList().Length ?? 0;

    public Task<ToolResponse> ExecuteAsync(ToolRequest request, CancellationToken ct)
    {
        if (EmitsWrites)
        {
            ProjectWriteObserved?.Invoke(this, EventArgs.Empty);
            ProjectWriteObserved?.Invoke(this, EventArgs.Empty);
        }

        if (Cancels)
            throw new OperationCanceledException(ct);

        return Task.FromResult(new ToolResponse
        {
            Ok = Succeeds,
            Error = Succeeds ? string.Empty : "Synthetic partial failure."
        });
    }

    public IReadOnlyList<ToolDefinition> GetToolDefinitions()
    {
        return
        [
            new ToolDefinition
            {
                Name = "WriteFixture",
                Description = "Applies synthetic edits.",
                ArgumentsSchema = new JObject()
            }
        ];
    }
}
