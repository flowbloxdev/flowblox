using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.VisualTree;
using FlowBlox.AIAssistant.History;
using FlowBlox.AIAssistant.Models;
using FlowBlox.AppWindow.Contents;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util;
using FlowBlox.UICore.Avalonia.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeAssistantAsync(Action<bool, string> check, string directory)
    {
        var historyOption = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.AIAssistantHistoryDirectory);
        var originalHistoryDirectory = historyOption.Value;
        var quickStartOption = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PopUpAiAssistantQuickStartCompleted);
        var originalQuickStartCompleted = quickStartOption?.Value;
        if (quickStartOption == null)
        {
            quickStartOption = new FlowBlox.Core.Models.Components.OptionElement(
                OptionsConstants.PopUpAiAssistantQuickStartCompleted, bool.TrueString,
                "Synthetic completed onboarding", FlowBlox.Core.Models.Components.OptionElement.OptionType.Boolean);
            FlowBloxOptions.GetOptionInstance().OptionCollection[quickStartOption.Name] = quickStartOption;
        }
        quickStartOption.Value = bool.TrueString;
        historyOption.Value = Path.Combine(directory, "assistant-histories");
        var panel = _window.Panels().OfType<AIAssistantView>().Single();
        _window.UpdateUI();
        var view = await ActivateNativePanelAsync<FlowBlox.UICore.Avalonia.Views.AIAssistantControl>(panel);
        var model = view.ViewModel;
        try
        {
            var history = new AiAssistantHistoryDocument
            {
                HistoryGuid = Guid.NewGuid(),
                ProjectGuid = FlowBloxProjectManager.Instance.ActiveProject.ProjectGuid,
                CreatedAt = DateTimeOffset.Now,
                UpdatedAt = DateTimeOffset.Now,
                SessionMessages = new()
                {
                    new FlowBlox.AIAssistant.Builder.AssistantSingleMessage { MessageRole = "user", Message = "Synthetic diagnostic request" },
                    new FlowBlox.AIAssistant.Builder.AssistantSingleMessage { MessageRole = "assistant", Message = "Synthetic diagnostic response" }
                },
                Usage = new AssistantSessionUsage
                {
                    Requests = 1,
                    EstimatedCost = 0.25m,
                    CostWithoutCaching = 0.50m
                },
                Transcripts = new()
                {
                    new AssistantTranscriptLine { Kind = AssistantTranscriptKind.User, Text = "Synthetic prompt" },
                    new AssistantTranscriptLine
                    {
                        Kind = AssistantTranscriptKind.Assistant,
                        Text = "## Synthetic answer\n\n**Formatted** text and a list:\n- first\n- second\n\n```csharp\nreturn 42;\n```",
                        InternalContent = "Synthetic diagnostic detail"
                    }
                }
            };
            AiAssistantHistoryStore.Instance.Initialize(history.ProjectGuid);
            var historyPath = AiAssistantHistoryStore.Instance.CreateOrUpdateHistory(history, null);
            model.HistoryViewModel.Refresh();
            check(model.IsHistoryOverviewVisible && model.HistoryViewModel.Histories.Any(item => item.FilePath == historyPath),
                "Native Assistant lists a persisted project-scoped history using the existing history store");
            var item = model.HistoryViewModel.Histories.Single(entry => entry.FilePath == historyPath);
            model.HistoryViewModel.OpenHistoryCommand.Execute(item);
            await Task.Delay(150);
            view.UpdateLayout();
            check(model.IsChatVisible && model.ChatViewModel.Transcript.Count == 2,
                "Opening the persisted history restores the original transcript and chat navigation");
            check(model.ChatViewModel.HasSessionUsage && view.GetVisualDescendants().OfType<TextBlock>()
                    .Any(label => label.IsEffectivelyVisible && label.Text?.Contains("$0.25") == true),
                "Restoring assistant history renders its persisted session cost without a provider request");
            var cards = view.GetVisualDescendants().OfType<AssistantTranscriptCard>().ToArray();
            File.WriteAllText(Path.Combine(directory, "native-assistant-layout.txt"),
                $"View={view.Bounds}; cards={cards.Length}; " + string.Join("; ", cards.Select(card =>
                    $"card={card.Bounds}, details={card.FindControl<Expander>("InternalDetails").IsVisible}, body={card.FindControl<Markdown.Avalonia.MarkdownScrollViewer>("Body").Bounds}")));
            SaveNativeControlImage(view, Path.Combine(directory, "native-assistant-chat.png"));
            check(cards.Length == 2 && cards[1].FindControl<Expander>("InternalDetails").IsVisible &&
                  cards[1].FindControl<Markdown.Avalonia.MarkdownScrollViewer>("Body").Bounds.Height > 40,
                "Assistant history renders native Markdown with a code block and expandable diagnostic content");
            await CheckNativeAssistantDebugAsync(panel, history, check, directory);
            check(!view.FindControl<Button>("SubmitButton").IsEffectivelyEnabled &&
                  !view.FindControl<Button>("PauseButton").IsEffectivelyEnabled,
                "An idle restored chat disables empty submit and runtime pause actions");
            SaveNativeControlImage(view, Path.Combine(directory, "native-assistant-chat.png"));

            model.ChatViewModel.CurrentInput = "Synthetic unsent follow-up";
            await Task.Delay(25);
            check(view.FindControl<TextBox>("PromptTextBox").Text == "Synthetic unsent follow-up" &&
                  model.ChatViewModel.SubmitCommand.CanExecute(null),
                "The native prompt binds to the original submit state without making a provider request");
            var prompt = view.FindControl<TextBox>("PromptTextBox");
            prompt.CaretIndex = prompt.Text.Length;
            prompt.RaiseEvent(new global::Avalonia.Input.KeyEventArgs
            {
                RoutedEvent = global::Avalonia.Input.InputElement.KeyDownEvent,
                Key = global::Avalonia.Input.Key.Enter,
                KeyModifiers = global::Avalonia.Input.KeyModifiers.Control
            });
            check(model.ChatViewModel.CurrentInput.Contains(Environment.NewLine) && !model.ChatViewModel.IsBusy,
                "Ctrl+Enter inserts a native prompt line break without submitting a provider request");
            model.BackToHistoryCommand.Execute(null);
            await Task.Delay(50);
            check(model.IsHistoryOverviewVisible && model.HistoryViewModel.Histories.Any(entry => entry.HistoryGuid == history.HistoryGuid),
                "Returning from a persisted chat retains its history and restores overview navigation");
            model.NewChatCommand.Execute(null);
            await Task.Delay(25);
            check(model.IsChatVisible && model.ChatViewModel.Transcript.Count == 0 && model.ChatViewModel.CurrentInput == string.Empty,
                "A new chat clears the restored transcript and draft through the existing session lifecycle");
            SaveNativeControlImage(view, Path.Combine(directory, "native-assistant-new-chat.png"));
        }
        finally
        {
            historyOption.Value = originalHistoryDirectory;
            if (originalQuickStartCompleted == null)
                FlowBloxOptions.GetOptionInstance().OptionCollection.Remove(OptionsConstants.PopUpAiAssistantQuickStartCompleted);
            else
                quickStartOption.Value = originalQuickStartCompleted;
        }
    }
}
