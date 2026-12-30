using FlowBlox.AIAssistant.Models;

namespace FlowBlox.UICore.Shared.Interfaces;

/// <summary>
/// Provides desktop actions without coupling the shared assistant state to a UI framework.
/// </summary>
public interface IAssistantDesktopServices
{
    Task CopyTextAsync(string text);

    void OpenInEditor(string text, string subject);

    Task<bool> ConfirmProjectExecutionAsync(string projectFile, string reason, ToolRequest request);
}
