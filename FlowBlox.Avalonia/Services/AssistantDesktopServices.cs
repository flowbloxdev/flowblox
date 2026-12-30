#nullable enable

using System.Threading.Tasks;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using FlowBlox.AIAssistant.Models;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.Utilities;
using FlowBlox.UICore.Avalonia.Views;

namespace FlowBlox.AvaloniaDesktop.Services;

public sealed class AssistantDesktopServices(IOwnerService owners) : IAssistantDesktopServices
{
    public async Task CopyTextAsync(string text)
    {
        await Dispatcher.UIThread.InvokeAsync(() =>
            owners.GetCurrentOwner().Clipboard!.SetTextAsync(text));
    }

    public void OpenInEditor(string text, string subject) => FlowBlox.UICore.Shared.Utilities.DesktopFileEditor.OpenUsingEditor(text, subject);

    public async Task<bool> ConfirmProjectExecutionAsync(string projectFile, string reason, ToolRequest request) =>
        await Dispatcher.UIThread.InvokeAsync(() => ShowProjectConfirmation(projectFile, reason, request));

    private async Task<bool> ShowProjectConfirmation(string projectFile, string reason, ToolRequest request)
    {
        var window = new ExternalProjectExecutionConfirmationWindow(
            projectFile,
            reason,
            request.ConfirmationInputParameters,
            allowRememberApproval: string.IsNullOrWhiteSpace(request.Arguments?.Value<string>("projectSpaceGuid")),
            projectSpaceGuid: request.Arguments?.Value<string>("projectSpaceGuid"),
            projectSpaceVersion: request.Arguments?.Value<int?>("projectSpaceVersion"),
            reviewProject: DesktopProjectLauncher.Open);
        var approved = await NativeDialogHost.ShowAsync(window, owners);
        request.RememberProjectApproval = approved && window.RememberProjectApproval;
        return approved;
    }
}
