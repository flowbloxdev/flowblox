using FlowBlox.AIAssistant.Models;

namespace FlowBlox.AIAssistant.Tools
{
    public interface IFlowBloxAIToolApi
    {
        /// <summary>
        /// Reports direct project writes, including writes made before a tool fails or is cancelled.
        /// Component working copies remain part of the editor's normal commit and undo workflow.
        /// </summary>
        event EventHandler? ProjectWriteObserved;

        Task<ToolResponse> ExecuteAsync(ToolRequest request, CancellationToken ct);
        IReadOnlyList<ToolDefinition> GetToolDefinitions();
    }
}
