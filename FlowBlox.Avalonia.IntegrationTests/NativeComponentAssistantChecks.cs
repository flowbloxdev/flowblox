using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using FlowBlox.AIAssistant.Models;
using FlowBlox.AIAssistant.Tools;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.FlowBlocks.TextOperations;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util;
using FlowBlox.UICore.Views;
using Newtonsoft.Json.Linq;
using Native = FlowBlox.UICore.Avalonia.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeComponentAssistantAsync(Action<bool, string> check, string directory)
    {
        var historyOption = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.AIAssistantHistoryDirectory);
        var previousDirectory = historyOption.Value;
        historyOption.Value = Path.Combine(directory, "component-histories");
        var registry = FlowBloxProjectManager.Instance.ActiveProject.FlowBloxRegistry;
        var block = new FormatFlowBlock { Name = "SyntheticComponentAssistant", FormatExpression = "Before" };
        block.ReferencedFlowBlocks.Add(registry.GetStartFlowBlock());
        registry.PostProcessFlowBlockCreated(block);
        registry.Register(block);
        var window = new Native.PropertyWindow(new PropertyWindowArgs(block));
        try
        {
            window.Show(_window);
            await WaitNativePropertyAsync(() => window.Bounds.Width > 0);
            var rail = window.FindControl<Native.ComponentAssistantView>("ComponentAssistant");
            var toggle = rail.FindControl<ToggleButton>("AssistantToggle");
            var collapsedWidth = window.Bounds.Width;
            toggle.IsChecked = true;
            await WaitNativePropertyAsync(() => rail.GetVisualDescendants().OfType<Native.AIAssistantControl>().Any());
            var control = rail.GetVisualDescendants().OfType<Native.AIAssistantControl>().Single();
            var model = control.ViewModel;
            var context = model.ChatViewModel.ComponentContext;
            check(rail.IsVisible && model.IsComponentMode && model.IsChatVisible &&
                  ReferenceEquals(context.Target, window.ViewModel.WorkingCopy) && window.Width > collapsedWidth,
                "Native component rail expands into a chat scoped to the current property transaction");
            SaveNativeOptionsImage(window, Path.Combine(directory, "native-component-assistant.png"));
            toggle.IsChecked = false;
            await WaitNativePropertyAsync(() => Math.Abs(window.Bounds.Width - collapsedWidth) < 2);
            toggle.IsChecked = true;
            check(ReferenceEquals(control, rail.GetVisualDescendants().OfType<Native.AIAssistantControl>().Single()),
                "Collapsing restores the editor width and reopening retains the component conversation");

            var configuration = model.GetConfiguration(out var error);
            if (!string.IsNullOrWhiteSpace(error))
                throw new InvalidOperationException(error);
            var settings = new Native.PropertyWindow(new PropertyWindowArgs(configuration, detached: true));
            try
            {
                settings.Show(window);
                var api = new DefaultToolApi { ComponentContext = context };
                var response = await Task.Run(() => api.ExecuteAsync(new ToolRequest
                {
                    ToolName = "UpdateFlowBlock",
                    Arguments = new JObject
                    {
                        ["name"] = block.Name,
                        ["path"] = "/FormatExpression",
                        ["value"] = "After"
                    }
                }, CancellationToken.None));
                check(response.Ok && window.ViewModel.IsDirty &&
                      ((FormatFlowBlock)window.ViewModel.WorkingCopy).FormatExpression == "After" &&
                      block.FormatExpression == "Before" &&
                      !settings.FindControl<Native.ComponentAssistantView>("ComponentAssistant").IsVisible,
                    "Assistant tools refresh only the working copy while detached settings are open without recursive assistant rails");
            }
            finally
            {
                settings.Close();
            }

            model.ChatViewModel.OpenDebugToolsCommand.Execute(null);
            await WaitNativePropertyAsync(() => window.OwnedWindows.OfType<Native.AiAssistantDebugView>().Any());
            var debug = window.OwnedWindows.OfType<Native.AiAssistantDebugView>().Single();
            check(debug.Owner == window && debug.WindowStartupLocation == WindowStartupLocation.CenterOwner,
                "Component diagnostics opens as a native child centered on the property owner");
            debug.Close();
            check(await window.ViewModel.ApplyAsync(withoutVerification: true) && block.FormatExpression == "After",
                "Property Apply commits assistant changes through the original transaction lifecycle");
            var replacement = rail.GetVisualDescendants().OfType<Native.AIAssistantControl>().Single();
            check(context.IsClosed && !ReferenceEquals(control, replacement) &&
                  ReferenceEquals(replacement.ViewModel.ChatViewModel.ComponentContext.Target, window.ViewModel.WorkingCopy),
                "Apply invalidates the old assistant context and binds a fresh chat to the renewed working copy");
            var closingContext = replacement.ViewModel.ChatViewModel.ComponentContext;
            window.Close();
            check(closingContext.IsClosed && block.FormatExpression == "After",
                "Closing the native property window invalidates its remaining assistant context");

            var readOnly = new Native.PropertyWindow(new PropertyWindowArgs(block, readOnly: true));
            try
            {
                readOnly.Show(_window);
                check(!readOnly.FindControl<Native.ComponentAssistantView>("ComponentAssistant").IsVisible && !readOnly.CanCommit,
                    "Read-only property windows offer no component assistant mutation rail");
            }
            finally
            {
                readOnly.Close();
            }
        }
        finally
        {
            if (window.IsVisible)
                window.Close();
            historyOption.Value = previousDirectory;
        }
    }
}
