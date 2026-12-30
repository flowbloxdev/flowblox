using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using FlowBlox.AvaloniaDesktop.Dialogs;
using FlowBlox.UICore.Views;
using Border = System.Windows.Controls.Border;
using Button = Avalonia.Controls.Button;
using RoutedEventArgs = Avalonia.Interactivity.RoutedEventArgs;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeConnectionCancellationAsync(Action<bool, string> check)
    {
        _window.ActivatePanel(ProjectPanelView);
        await Task.Delay(150);
        var control = ProjectPanelView.GraphControl;
        var model = control.ViewModel;
        foreach (var arrow in model.Arrows)
        {
            check(IsOnConnectionCardEdge(arrow.From, arrow.X1, arrow.Y1),
                $"{arrow.Kind} connection starts on the source card edge ({arrow.From.Name})");
            check(IsOnConnectionCardEdge(arrow.To, arrow.X2, arrow.Y2),
                $"{arrow.Kind} connection ends on the target card edge ({arrow.To.Name})");
        }
        var canvas = control.FindControl<FlowBlox.UICore.Avalonia.Views.ProjectGraphCanvas>("GraphCanvas");
        var node = model.Nodes.Last(model.CanStartConnectionFrom);
        var point = new global::Avalonia.Point(node.X + node.Width / 2, node.Y + 12);
        foreach (var temporary in new[] { false, true })
        {
            var mode = temporary ? "Ctrl+Shift" : "toolbar";
            model.SelectModeCommand.Execute(null);
            if (temporary)
                model.SetTemporaryConnectionMode(true);
            else
                model.ConnectionModeCommand.Execute(null);
            var pointer = PressNativeGraph(canvas.Cards[node], canvas, point);
            check(canvas.PreviewStart != null && ReferenceEquals(pointer.Captured, canvas),
                $"{mode} native connection starts with canvas capture");
            ReleaseNativeGraph(canvas, pointer, point);
            await Task.Delay(50);
            var arrowCount = model.Arrows.Count;
            try
            {
                check(canvas.PreviewStart == null && pointer.Captured == null,
                    $"{mode} rejected native connection releases capture and preview");
                MoveNativeGraph(canvas, pointer, point);
                check(canvas.PreviewStart == null && model.Arrows.Count == arrowCount,
                    $"{mode} rejected self-connection remains finished without creating an arrow");
            }
            finally
            {
                model.SetTemporaryConnectionMode(false);
                model.SelectModeCommand.Execute(null);
            }
            await Task.Delay(25);
        }
    }

    private static bool IsOnConnectionCardEdge(
        FlowBlox.UICore.ViewModels.ProjectPanel.FlowBlockNodeViewModel node,
        double x,
        double y)
    {
        const double tolerance = 0.01d;
        var bounds = new Rect(node.X, node.Y, node.Width, node.Height);
        return x >= bounds.Left - tolerance && x <= bounds.Right + tolerance
            && y >= bounds.Top - tolerance && y <= bounds.Bottom + tolerance
            && (Math.Abs(x - bounds.Left) < tolerance || Math.Abs(x - bounds.Right) < tolerance
                || Math.Abs(y - bounds.Top) < tolerance || Math.Abs(y - bounds.Bottom) < tolerance);
    }
}
