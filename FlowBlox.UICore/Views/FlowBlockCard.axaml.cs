using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Media;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.ViewModels.ProjectPanel;
using FlowBlox.UICore.Avalonia.Utilities;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class FlowBlockCard : UserControl
{
    public FlowBlockNodeViewModel Node { get; }

    public FlowBlockCard(FlowBlockNodeViewModel node, ProjectPanelViewModel graph)
    {
        Node = node;
        InitializeComponent();
        DataContext = node;
        RowsList.ItemTemplate = new FuncDataTemplate<FlowBlockRenderRowViewModel>((row, _) => new FlowBlockCardRow(row!, graph));
        ContextMenu = new ContextMenu
        {
            DataContext = graph,
            ItemsSource = new Control[]
            {
                new MenuItem
                {
                    [!MenuItem.HeaderProperty] = new Binding(nameof(ProjectPanelViewModel.EditSelectionHeader)),
                    Command = graph.EditSelectionCommand,
                    Icon = ActionImage.Create("FlowBlox.Image.Edit")
                },
                CommandItem(ProjectPanelTexts.Get("ContextMenu_ShowInputDatasets"), graph.ShowInputInsightCommand, "ProjectPanel.Image.Input"),
                CommandItem(ProjectPanelTexts.Get("ContextMenu_ShowOutputDatasets"), graph.ShowOutputInsightCommand, "FlowBlox.Image.OpenDetails"),
                new Separator(),
                CommandItem(ProjectPanelTexts.Get("ContextMenu_ManageNotifications"), graph.ManageNotificationsCommand, "ProjectPanel.Image.Override"),
                new MenuItem
                {
                    [!MenuItem.HeaderProperty] = new Binding(nameof(ProjectPanelViewModel.ToggleBreakpointHeader)),
                    Command = graph.ToggleBreakpointCommand,
                    Icon = ActionImage.Create("ProjectPanel.Image.Breakpoint")
                },
                new MenuItem
                {
                    Header = ProjectPanelTexts.Get("ContextMenu_ManageExecutionIndex"),
                    Icon = ActionImage.Create("ProjectPanel.Image.Index"),
                    ItemsSource = new[]
                    {
                        CommandItem(ProjectPanelTexts.Get("ContextMenu_DefineExecutionIndex"), graph.DefineExecutionIndexCommand, "FlowBlox.Image.AddObject"),
                        CommandItem(ProjectPanelTexts.Get("ContextMenu_RemoveExecutionIndex"), graph.RemoveExecutionIndexCommand, "FlowBlox.Image.Delete")
                    }
                },
                new MenuItem
                {
                    Header = ProjectPanelTexts.Get("ContextMenu_DeleteFlowBlock"),
                    Command = graph.DeleteSelectionCommand,
                    InputGesture = new global::Avalonia.Input.KeyGesture(global::Avalonia.Input.Key.Delete),
                    Icon = ActionImage.Create("FlowBlox.Image.Delete")
                }
            }
        };
    }

    private static MenuItem CommandItem(string header, System.Windows.Input.ICommand command, string icon) => new()
    {
        Header = header,
        Command = command,
        Icon = ActionImage.Create(icon)
    };
}
