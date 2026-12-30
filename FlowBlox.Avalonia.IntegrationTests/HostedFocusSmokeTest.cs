using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Dock.Model.Controls;
using Dock.Model.Core;
using Avalonia;
using Avalonia.Controls;
using FlowBlox.UICore.Avalonia.Views;
using FlowBlox.AppWindow.Contents;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckHostedFocusAsync(Action<bool, string> check)
    {
        _window.ActivatePanel(ProjectPanelView);
        _window.ActivatePanel(FieldPanel);
        _window.UpdateLayout();
        await Task.Delay(250);

        void FocusShell()
        {
            ((global::Avalonia.Controls.Control)MainMenu.Items[0]).Focus();
            check(((global::Avalonia.Controls.Control)MainMenu.Items[0]).IsFocused, "Native focus moved to Avalonia shell");
        }

        void ClickCanvas()
        {
            var canvas = ProjectPanelView.GraphControl.FindControl<ProjectGraphCanvas>("GraphCanvas");
            var location = new global::Avalonia.Point(5, 5);
            var pointer = PressNativeGraph(canvas, canvas, location);
            ReleaseNativeGraph(canvas, pointer, location);
        }

        FocusShell();
        ClickCanvas();
        await Task.Delay(100);
        check(ProjectPanelView.GraphControl.CanHandleHostedShortcut,
            "Blank project canvas click receives Avalonia keyboard focus");
        var project = _window.WorkspaceFactory.GetDockable<IDockable>(nameof(ProjectPanel));
        check(((IDock)project.Owner).ActiveDockable == project &&
              ((IRootDock)Workspace.Layout).FocusedDockable == project,
            "Project canvas click synchronizes active and focused dock");

        var fieldView = (FlowBlox.UICore.Avalonia.Views.FieldViewControl)FieldPanel.Content;
        var textBox = global::Avalonia.Controls.ControlExtensions.FindControl<global::Avalonia.Controls.TextBox>(fieldView, "FilterTextBox");
        var previousText = textBox.Text;
        FocusShell();
        textBox.Focus();
        await Task.Delay(100);
        check(textBox.IsFocused,
            "Native field filter retains Avalonia keyboard focus without a child HWND");
        textBox.RaiseEvent(new global::Avalonia.Input.TextInputEventArgs
        {
            RoutedEvent = global::Avalonia.Input.InputElement.TextInputEvent,
            Text = "x"
        });
        check(textBox.Text.Length == previousText.Length + 1, "Native field filter accepts routed text input");
        textBox.Text = previousText;

        FocusShell();
        ClickCanvas();
        await Task.Delay(100);
        check(ProjectPanelView.GraphControl.CanHandleHostedShortcut && !textBox.IsKeyboardFocusWithin,
            "Project canvas regains focus after text field and Avalonia shell");
    }
}
