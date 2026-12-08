using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Util.LocalAI;
using FlowBlox.UICore.Utilities;
using FlowBlox.UICore.ViewModels.PropertyView;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.UICore.Operations;
using FlowBlox.UICore.ViewModels.LocalAI;
using FlowBlox.UICore.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private static void CheckLocalAISetupInPropertyWindow(Action<bool, string> check, string directory)
    {
        foreach (var culture in new[] { "en-US", "de-DE" })
            CheckLocalAISetupInPropertyWindow(check, directory, culture);
    }

    private static void CheckLocalAISetupInPropertyWindow(Action<bool, string> check, string directory, string culture)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
        var previousProject = FlowBloxProjectManager.Instance.ActiveProject;
        var project = new FlowBloxProject();
        FlowBloxProjectManager.Instance.ActiveProject = project;
        var block = new OnnxGenAIFlowBlock { Name = "SyntheticLocalAI" };
        project.FlowBloxRegistry.PostProcessFlowBlockCreated(block);
        project.FlowBloxRegistry.RegisterFlowBlock(block);
        var editor = new PropertyWindow(new PropertyWindowArgs(block));
        var openSetup = Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            var closeSetup = Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                var setup = Application.Current.Windows.OfType<LocalAISetupWindow>().Single();
                try
                {
                    var model = (LocalAISetupViewModel)setup.DataContext;
                    var propertyView = ((PropertyWindowViewModel)editor.DataContext).PropertyViewModel;
                    var providerTab = propertyView.Tabs.Single(tab => tab.Controls.Any(control => control.PropertyName == nameof(OnnxGenAIFlowBlock.AiExecutionProvider)));
                    propertyView.SelectedTab = providerTab;
                    editor.UpdateLayout();
                    var providerControl = providerTab.Controls.Single(control => control.PropertyName == nameof(OnnxGenAIFlowBlock.AiExecutionProvider));
                    var providerSelector = MenuVisuals<EnumerationDropDownControl>(providerControl.Control).Single();
                    check(!providerSelector.IsHitTestVisible && !providerSelector.Focusable && !providerSelector.IsTabStop &&
                        Equals(providerControl.Value, OnnxExecutionProviderSettings.Current),
                        "ONNX provider remains visible as a read-only global option in the real property editor");
                    check(setup.IsVisible && setup.Owner == editor && model.CanConfigure,
                        "Local AI setup opens from a property transaction and is owned by its editor");
                    check(model.Steps.Count == 4 && !model.Steps[1].CanOverwrite && !model.Steps[2].OverwriteExisting &&
                        model.Steps[3].OverwriteExisting,
                        "Setup displays the global provider without an override and keeps script/model overwrite choices");
                    check(model.Models.Count == 4 && model.Models.Take(2).All(card => card.HardwareRecommendation == "CPU") &&
                        model.Models.Skip(2).All(card => !string.IsNullOrWhiteSpace(card.HardwareRecommendation) && card.HardwareRecommendation != "CPU"),
                        "Local AI setup shows two compact CPU presets and two powerful GPU presets with localized badges");
                    check(model.Models[2].Model == LocalAIModel.Phi4 && model.Models[3].Model == LocalAIModel.Qwen3LargeInstruct,
                        "Large model presets follow compact models in the setup cards");
                    setup.UpdateLayout();
                    ((Panel)setup.Content).Background = System.Windows.Media.Brushes.White;
                    SaveMenuImage(directory, (FrameworkElement)setup.Content, $"local-ai-model-cards-{culture}.png");
                    var steps = MenuVisuals<ListView>(setup).Single();
                    steps.ScrollIntoView(model.Steps.Last());
                    setup.UpdateLayout();
                    // Capture the pane on the window background without the window's opening transition.
                    ((Panel)setup.Content).Background = System.Windows.Media.Brushes.White;
                    SaveMenuImage(directory, (FrameworkElement)setup.Content, $"local-ai-setup-in-property-window-{culture}.png");
                }
                finally
                {
                    setup.Close();
                }
            }));
            try
            {
                var action = new OnnxFlowBlockUIActions(block);
                check(action.CanConfigureLocalAI(), "Local AI setup is enabled for the original action target during a property transaction");
                action.ConfigureLocalAI();
            }
            finally
            {
                closeSetup.Abort();
                editor.Close();
            }
        }));
        try
        {
            editor.ShowDialog();
            check(project.InputFiles.Count == 0 && !project.FlowBloxRegistry.GetUserFields().Any(),
                "Closing the setup without configuring leaves global resources unchanged");
        }
        finally
        {
            openSetup.Abort();
            editor.Close();
            FlowBloxProjectManager.Instance.ActiveProject = previousProject;
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }
}
