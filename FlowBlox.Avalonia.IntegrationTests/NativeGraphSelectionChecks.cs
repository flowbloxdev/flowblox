using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.AvaloniaDesktop.Providers;
using FlowBlox.UICore.Avalonia.Views;
using FlowBlox.UICore.ViewModels.ProjectPanel;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeGraphSelectionAndIndexAsync(
        ProjectPanelControl view,
        FlowBlockNodeViewModel start,
        FlowBlockNodeViewModel target,
        Action<bool, string> check,
        string directory)
    {
        var model = view.ViewModel;
        var canvas = view.FindControl<ProjectGraphCanvas>("GraphCanvas");
        model.SelectNode(target, toggle: false, extend: false);
        canvas.Focus();
        canvas.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.A, KeyModifiers = KeyModifiers.Control });
        check(model.Nodes.All(node => node.IsSelected), "Ctrl+A on the native graph selects every FlowBlock through the original selection command");
        model.SelectNode(target, toggle: false, extend: false);
        canvas.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Right, KeyModifiers = KeyModifiers.Control });
        check(target.IsSelected && !start.IsSelected && model.Nodes.Where(node => node.X > target.X - 20).All(node => node.IsSelected),
            "Ctrl+Right extends native selection to the right of the anchor using the original directional rule");
        model.SelectNode(target, toggle: false, extend: false);
        var point = new Point(start.X + 50, start.Y + 12);
        var pointer = PressNativeGraph(canvas.Cards[start], canvas, point, KeyModifiers.Control);
        ReleaseNativeGraph(canvas, pointer, point);
        check(start.IsSelected && target.IsSelected, "Ctrl-click adds a second native card without clearing the existing selection");
        pointer = PressNativeGraph(canvas.Cards[start], canvas, point, KeyModifiers.Control);
        ReleaseNativeGraph(canvas, pointer, point);
        check(!start.IsSelected && target.IsSelected, "Ctrl-click on a selected native card removes only that card from the selection");

        model.SelectNode(target, toggle: false, extend: false);
        var before = target.InternalFlowBlock.ExecutionIndex;
        var card = canvas.Cards[target];
        var menu = card.ContextMenu;
        menu.Open(card);
        var submenu = menu.Items.OfType<MenuItem>().Single(item => item.Items.OfType<MenuItem>()
            .Any(child => ReferenceEquals(child.Command, model.DefineExecutionIndexCommand)));
        submenu.IsSubMenuOpen = true;
        await WaitNativePropertyAsync(() => submenu.IsSubMenuOpen);
        submenu.Items.OfType<MenuItem>().Single(item => ReferenceEquals(item.Command, model.DefineExecutionIndexCommand)).Command.Execute(null);
        menu.Close();
        var dialog = await WaitNativeOwnedAsync<ExecutionIndexWindow>(_window);
        try
        {
            dialog.FindControl<TextBox>("ExecutionIndexTextBox").Text = "27";
            await WaitNativePropertyAsync(() => dialog.FindControl<Button>("SaveButton").IsEffectivelyEnabled);
            InvokeOptionsButton(dialog.FindControl<Button>("SaveButton"));
            await WaitNativePropertyAsync(() => target.InternalFlowBlock.ExecutionIndex == 27);
            view.UpdateLayout();
            check(target.HasExecutionIndex && card.GetVisualDescendants().OfType<TextBlock>()
                    .Any(text => text.IsEffectivelyVisible && text.Text == "#27"),
                "Editing execution index from the native card context menu refreshes its visible index badge");
            SaveNativeControlImage(card, Path.Combine(directory, "native-card-execution-index.png"));
            FlowBloxServiceLocator.Instance.GetService<FlowBloxProjectComponentProvider>().GetCurrentChangelist().Undo();
            await WaitNativePropertyAsync(() => target.InternalFlowBlock.ExecutionIndex == before);
            view.UpdateLayout();
            check(card.GetVisualDescendants().OfType<TextBlock>().All(text => !text.IsEffectivelyVisible || text.Text != "#27"),
                "Undoing native execution-index editing refreshes the same card without leaving a stale badge");
        }
        finally
        {
            if (dialog.IsVisible)
                dialog.Close(false);
        }
    }
}
