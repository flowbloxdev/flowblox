using FlowBlox.Core.Models.FlowBlocks.Web;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.QuickStarts;
using System.IO;
using FlowBlox.Core.Interfaces;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
using FlowBlox.Core.Models.FlowBlocks.AIRemote;
using FlowBlox.Core.Models.Components.Knowledge.VectorStores;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.UICore.PopUp.Provider;
using FlowBlox.UICore.PopUp.Views;
using FlowBlox.UICore.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private void CheckQuickStartMenu(Action<bool, string> check, string directory)
    {
        var quickStartService = FlowBloxServiceLocator.Instance.GetService<IQuickStartService>();
        var definitions = quickStartService.GetTargetTypes().Select(type => quickStartService.Get(type)).ToArray();
        var menu = _window.Menus.SelectMany(item => item.DropDownItems)
            .Single(item => item.DropDownItems.Count == definitions.Length
                && definitions.All(definition => item.DropDownItems.Any(entry => Equals(entry.Tag, definition.TargetType))));

        foreach (var definition in definitions)
        {
            var entry = menu.DropDownItems.Single(item => Equals(item.Tag, definition.TargetType));
            var opened = false;
            var close = Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                var popup = Application.Current.Windows.OfType<ComponentPopupWindow>().Single();
                opened = popup.IsVisible && !string.IsNullOrWhiteSpace(popup.Title);
                if (definition.TargetType == typeof(AIPromptFlowBlock))
                {
                    CheckAIPromptQuickStartNavigation(popup, directory, check);
                    CheckQuickStartImageZoom(popup, directory, check);
                }
                if (definition.TargetType == typeof(VectorStore))
                    CheckVectorStoreQuickStartNavigation(popup, directory, check);
                if (definition.TargetType == typeof(WebBrowserFlowBlock))
                {
                    ((Button)popup.FindName("NextButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    popup.UpdateLayout();
                    SaveMenuImage(directory, (FrameworkElement)popup.Content, "web-browser-quick-start-download.png");
                }

                popup.Close();
            }));
            try
            {
                entry.Execute(null);
            }
            finally
            {
                close.Abort();
            }

            check(opened, $"Help opens registered Quick Start without a configured target: {definition.TargetType.Name}");
        }
        CheckQuickStartCompletion(check);
        CheckLocalAISetupInPropertyWindow(check, directory);
    }

    private static void CheckQuickStartCompletion(Action<bool, string> check)
    {
        var quickStartService = FlowBloxServiceLocator.Instance.GetService<IQuickStartService>();
        var quickStartViewService = FlowBloxServiceLocator.Instance.GetService<IQuickStartViewService>();
        var target = new AIPromptFlowBlock();
        var definition = quickStartService.Get(typeof(AIPromptFlowBlock));
        var previousMetadata = definition.Metadata;
        var previousUserDataDirectory = GlobalPaths.UserDataDirectory;
        var temporaryDirectory = Path.Combine(Path.GetTempPath(), "FlowBloxQuickStartCompletion", Guid.NewGuid().ToString("N"));
        GlobalPaths.UseUserDataDirectory(temporaryDirectory);
        var complete = Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            var popup = Application.Current.Windows.OfType<ComponentPopupWindow>().Single();
            var next = (Button)popup.FindName("NextButton");
            for (var step = 0; step < definition.Steps.Count; step++)
                next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }));
        try
        {
            quickStartService.UpdateMetadata(typeof(AIPromptFlowBlock), new QuickStartMetadata { Visible = true });
            check(quickStartViewService.ShowForForced(target), "View service displays content supplied by the separate Quick Start service");
            check(!quickStartService.Get(typeof(AIPromptFlowBlock)).Metadata.Visible,
                "Completing a Quick Start updates visibility through the content service");
            check(quickStartService.GetForAutomaticDisplay(target) == null,
                "Completed guidance is suppressed for subsequent automatic opening");
            var manualWindow = quickStartViewService.CreateWindow(typeof(AIPromptFlowBlock));
            check(manualWindow != null, "Completed guidance remains available for explicit opening");
            manualWindow?.Close();
        }
        finally
        {
            complete.Abort();
            try
            {
                quickStartService.UpdateMetadata(typeof(AIPromptFlowBlock), previousMetadata);
            }
            finally
            {
                GlobalPaths.UseUserDataDirectory(previousUserDataDirectory);
                if (Directory.Exists(temporaryDirectory))
                    Directory.Delete(temporaryDirectory, recursive: true);
            }
        }
    }

    private static void CheckVectorStoreQuickStartNavigation(
        ComponentPopupWindow popup,
        string directory,
        Action<bool, string> check)
    {
        var image = (ZoomableImageView)popup.FindName("StepImage");
        var next = (Button)popup.FindName("NextButton");
        var previous = (Button)popup.FindName("PreviousButton");
        for (var step = 1; step <= 3; step++)
        {
            popup.UpdateLayout();
            check(image.Source != null && image.ActualWidth > 0 && image.ActualHeight > 0,
                $"Vector-store Quick Start renders its diagram on step {step}");
            SaveMenuImage(directory, (FrameworkElement)popup.Content, $"vector-store-quick-start-{step}.png");
            if (step < 3)
                next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        previous.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        previous.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(!previous.IsVisible && image.Source != null,
            "Vector-store Quick Start returns to its first step");
    }

    private static void CheckAIPromptQuickStartNavigation(
        ComponentPopupWindow popup,
        string directory,
        Action<bool, string> check)
    {
        var image = (ZoomableImageView)popup.FindName("StepImage");
        var next = (Button)popup.FindName("NextButton");
        var previous = (Button)popup.FindName("PreviousButton");
        var firstImage = image.Source;

        for (var step = 1; step <= 2; step++)
        {
            popup.UpdateLayout();
            check(image.Source != null && image.ActualWidth > 0 && image.ActualHeight > 0,
                $"AI Prompt Quick Start renders its illustration on step {step}");
            SaveMenuImage(directory, (FrameworkElement)popup.Content, $"ai-prompt-quick-start-{step}.png");

            if (step < 2)
            {
                var currentImage = image.Source;
                next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                check(!ReferenceEquals(image.Source, currentImage),
                    $"AI Prompt Quick Start advances from step {step}");
            }
        }

        previous.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(image.Source != null && image.Source.Width == firstImage.Width && !previous.IsVisible,
            "AI Prompt Quick Start returns to its first step");
    }
}
