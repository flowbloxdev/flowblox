using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Shared.Provider;
using FlowBloxSampleExtension;
using FlowBloxSampleExtension.Models.FlowBlocks.SampleCategory;
using FlowBloxSampleExtension.UI.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeExtensionActionAsync(Action<bool, string> check)
    {
        var registry = FlowBloxProjectManager.Instance.ActiveProject.FlowBloxRegistry;
        var block = new SampleExtensionFlowBlock { Name = "NativeExtensionDialogTarget" };
        FlowBloxServiceLocator.Instance.RegisterServicesFromCurrentAppDomain();
        FlowBloxOptions.GetOptionInstance().InitDefaults(false);
        registry.PostProcessFlowBlockCreated(block);
        block.OutputText = "Before";
        registry.Register(block);
        var caption = FlowBloxResourceUtil.GetLocalizedString("SampleExtensionFlowBlockUIActions_SampleAction", typeof(SampleExtensionResources));
        var action = new WorkspaceActionsProvider().GetToolStripItemsForComponent(block).Single(item => item.DisplayName == caption);
        action.Command.Execute(null);
        var window = (SampleWindow)await WaitForOptionsChildAsync(_window);
        try
        {
            check(window.Owner == _window && window.WindowStartupLocation == WindowStartupLocation.CenterOwner,
                "A discovered async extension action opens an Avalonia window centered on the workspace owner");
            var editor = window.FindControl<TextBox>("OutputEditor");
            editor.Text = "Applied";
            ClickOptionsButton(window, "ApplyButton");
            check(window.IsVisible && block.OutputText == "Applied",
                "Extension Apply commits the custom editor without closing");
            editor.Text = "Unsaved";
            ClickOptionsButton(window, "BackButton");
            check(!window.IsVisible && block.OutputText == "Applied",
                "Extension Back discards the next working copy after Apply");
        }
        finally
        {
            if (window.IsVisible)
                window.Close();
        }
    }
}
