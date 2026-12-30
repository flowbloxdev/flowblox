using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.VisualTree;
using FlowBlox.AIAssistant.Builder;
using FlowBlox.AIAssistant.Models;
using FlowBlox.AppWindow.Contents;
using FlowBlox.UICore.ViewModels;
using NativeDebug = FlowBlox.UICore.Avalonia.Views.AiAssistantDebugView;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeAssistantDebugAsync(
        AIAssistantView panel,
        AiAssistantHistoryDocument history,
        Action<bool, string> check,
        string directory)
    {
        panel.ShowDebugTools();
        var dialog = await WaitNativeOwnedAsync<NativeDebug>(_window);
        try
        {
            panel.ShowDebugTools();
            dialog.UpdateLayout();
            check(_window.OwnedWindows.OfType<NativeDebug>().Count() == 1 &&
                  dialog.ViewModel.Cards.Single().UsageMetrics.Count > 10 &&
                  dialog.GetVisualDescendants().OfType<FlowBlox.UICore.Avalonia.Utilities.ActionImage>().All(icon => icon.Source != null),
                "Assistant diagnostics reuse one native window and render session usage with the original MDI metric icons");
            SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-assistant-debug-usage.png"));

            var model = dialog.ViewModel;
            model.SelectedTopic = model.Topics.Single(topic => topic.Topic == AiAssistantDebugTopic.History);
            var cards = dialog.FindControl<ListBox>("CardList");
            cards.SelectedItems.Clear();
            foreach (var card in model.Cards.ToArray())
                cards.SelectedItems.Add(card);
            check(model.SelectedCards.Count == 2 && model.Editor.IsReadOnly &&
                  model.Editor.ContentText.Contains("Synthetic diagnostic request") && model.Editor.ContentText.Contains("Synthetic diagnostic response"),
                "Native diagnostic multi-selection combines the selected original history entries in its read-only content editor");

            history.SessionMessages.Add(new AssistantSingleMessage { MessageRole = "user", Message = "Background diagnostic update" });
            await Task.Run(() => model.Runtime.DiagnosticService.RestoreSession(history));
            await WaitNativePropertyAsync(() => model.Cards.Count == 3);
            check(model.SelectedCards.Count == 2 && cards.SelectedItems.Count == 2,
                "Background assistant snapshots refresh native diagnostic cards while preserving the selected message keys");

            model.SelectedTopic = model.Topics.Single(topic => topic.Topic == AiAssistantDebugTopic.SystemMessages);
            var kind = model.SystemMessageFilters.Kinds.First(option => model.Cards.Any(card => card.SystemMessageKind.ToString() == option.Key));
            var dropdown = dialog.FindControl<DropDownButton>("KindFilter");
            var flyout = (MenuFlyout)dropdown.Flyout;
            flyout.ShowAt(dropdown);
            await Task.Delay(35);
            var item = flyout.Items.Cast<MenuItem>().Single(entry => Equals(entry.Header, kind.Label));
            item.SetCurrentValue(MenuItem.IsCheckedProperty, true);
            await Task.Delay(35);
            check(model.Cards.Count > 0 && model.Cards.All(card => card.SystemMessageKind.ToString() == kind.Key),
                "The native diagnostic filter popup updates the original kind filter and limits visible system messages");
            flyout.Hide();
            model.SystemMessageFilters.ClearCommand.Execute(null);
            dialog.UpdateLayout();
            SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-assistant-debug-system.png"));
        }
        finally
        {
            dialog.Close();
        }
    }
}
