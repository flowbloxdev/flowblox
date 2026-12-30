using Avalonia.Controls;
using Avalonia.Media;
using FlowBlox.AIAssistant.Models;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class AssistantTranscriptCard : UserControl
{
    public AssistantTranscriptCard(AssistantTranscriptLine line, AiAssistantChatViewModel chat)
    {
        InitializeComponent();
        DataContext = line;
        InternalDetails.IsVisible = !string.IsNullOrWhiteSpace(line.InternalContent);
        InternalDetails.Header = AssistantChatTexts.Get("Transcript_Details");
        var (background, border, icon) = line.Kind switch
        {
            AssistantTranscriptKind.User => ("#E8F3FF", "#C8D9E8", "User"),
            AssistantTranscriptKind.Assistant => ("#F3F4F6", "#DCE3EB", "Assistant"),
            AssistantTranscriptKind.Error => ("#FDECEC", "#EFCCCC", "Error"),
            AssistantTranscriptKind.ToolSuccess => ("#EAF8EE", "#CFE7D6", "Success"),
            AssistantTranscriptKind.ToolPartialSuccess => ("#E7F6EA", "#CFE7D6", "Success"),
            AssistantTranscriptKind.ToolError => ("#FFF7DB", "#EBDDB6", "Warning"),
            AssistantTranscriptKind.ToolProcessing => ("#E8F3FF", "#C8D9E8", "Tool"),
            _ => ("#FFF7DB", "#EBDDB6", "Status")
        };
        CardBorder.Background = Brush.Parse(background);
        CardBorder.BorderBrush = Brush.Parse(border);
        CardBorder.HorizontalAlignment = line.Kind == AssistantTranscriptKind.User
            ? global::Avalonia.Layout.HorizontalAlignment.Right
            : global::Avalonia.Layout.HorizontalAlignment.Left;
        AttachedToVisualTree += (_, _) => KindImage.Source = this.FindResource("Assistant.Image." + icon) as IImage;

        ContextMenu = new ContextMenu
        {
            ItemsSource = new[]
            {
                new MenuItem
                {
                    Header = AssistantChatTexts.Get("ContextMenu_Copy"),
                    Command = chat.CopyTranscriptEntryCommand,
                    CommandParameter = line
                },
                new MenuItem
                {
                    Header = AssistantChatTexts.Get("ContextMenu_OpenInEditor"),
                    Command = chat.OpenTranscriptEntryInEditorCommand,
                    CommandParameter = line
                }
            }
        };
    }
}
