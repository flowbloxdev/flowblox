using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using FlowBlox.AIAssistant.History;
using FlowBlox.AIAssistant.Models;
using FlowBlox.UICore.ViewModels;
using FlowBlox.UICore.Views;
using Newtonsoft.Json;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckAssistantContextUsageAsync(FrameworkElement content, Action<bool, string> check, string directory)
    {
        var assistant = FindFieldSelectionVisual<AIAssistantControl>(content);
        ((AIAssistantViewModel)assistant.DataContext).NewChatCommand.Execute(null);
        var view = FindFieldSelectionVisual<AiAssistantChatView>(content);
        var viewModel = (AiAssistantChatViewModel)view.DataContext;
        var ring = (ContextUsageRing)view.FindName("ContextUsageIndicator");
        var historyPath = Path.Combine(directory, "context-usage-history.json");
        viewModel.StartNewHistory();
        await Task.Delay(50);
        check(ring.Visibility == Visibility.Collapsed, "Context ring is hidden before the chat has context usage");
        try
        {
            foreach (var percentage in new[] { 25, 50, 75, 100, 125 })
            {
                var history = new AiAssistantHistoryDocument
                {
                    HistoryGuid = Guid.NewGuid(),
                    CurrentContextTokens = percentage * 1200,
                    EffectiveContextLimit = 120000
                };
                File.WriteAllText(historyPath, JsonConvert.SerializeObject(history));
                viewModel.OpenHistory(new AiAssistantHistoryListItem { FilePath = historyPath });
                await Task.Delay(50);
                view.UpdateLayout();
                check(ring.Visibility == Visibility.Visible && Math.Abs(ring.Percentage - percentage) < 0.01,
                    $"Context ring follows restored and updated usage at {percentage} percent");
                check(Math.Abs(ring.ActualWidth - 18) <= 1 && Math.Abs(ring.ActualHeight - 18) <= 1,
                    $"Context ring retains compact toolbar dimensions with DPI rounding ({ring.ActualWidth:F1} x {ring.ActualHeight:F1})");
                SaveMenuImage(directory, view, $"assistant-context-{percentage}.png");
            }
        }
        finally
        {
            viewModel.StartNewHistory();
            await Task.Delay(50);
        }
        check(ring.Visibility == Visibility.Collapsed && ring.Percentage == 0,
            "Starting a fresh chat clears and hides the context ring");
    }
}
