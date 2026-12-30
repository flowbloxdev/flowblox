using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Provider.Project;
using FlowBlox.UICore.Shared.Interfaces;
using NativeSetup = FlowBlox.UICore.Avalonia.Views.LocalAISetupWindow;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeLocalAISetupAsync(Action<bool, string> check, string directory)
    {
        var project = FlowBloxProjectManager.Instance.ActiveProject;
        var registry = project.FlowBloxRegistry;
        var block = registry.CreateFlowBlockUnregistered<OnnxGenAIFlowBlock>();
        registry.PostProcessFlowBlockCreated(block);
        registry.Register(block);
        var service = FlowBloxServiceLocator.Instance.GetService<IProjectPanelDialogs>();
        var opening = service.ShowLocalAISetupAsync(project, block);
        var dialog = await WaitNativeOwnedAsync<NativeSetup>(_window);
        dialog.FindControl<ListBox>("ModelsList").SelectedIndex = 1;
        InvokeOptionsButton(dialog.FindControl<Button>("ConfigureButton"));
        var message = await WaitNativeOwnedAsync<FlowBlox.AvaloniaDesktop.Dialogs.MessageBoxWindow>(dialog);
        check(dialog.ViewModel.IsBusy && !dialog.FindControl<Button>("BackButton").IsEffectivelyEnabled &&
              dialog.ViewModel.Steps.All(step => step.Icon == "CheckCircleOutline"),
            "Native Local AI setup applies the selected model through the original five steps and prevents closing during its awaited completion message");
        ClickOptionsButton(message, "AcceptButton");
        await WaitNativePropertyAsync(() => !dialog.ViewModel.IsBusy);
        check(dialog.ViewModel.IsCompleted && !dialog.ViewModel.CanConfigure &&
              project.InputFiles.Any(file => file.FileName == "download_phi4_mini_instruct_onnx.py" && file.ExecuteBeforeRuntime) &&
              block.ModelFolder.Contains("phi4") && block.PropertySelectedFieldMap.ContainsKey(nameof(block.AiExecutionProvider)),
            "Native Local AI setup retains its configured provider reference and bundled startup script without downloading or executing a model");
        dialog.UpdateLayout();
        SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-local-ai-setup.png"));
        InvokeOptionsButton(dialog.FindControl<Button>("BackButton"));
        await opening;
    }
}
