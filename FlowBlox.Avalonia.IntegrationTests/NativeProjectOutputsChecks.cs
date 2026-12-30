using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.VisualTree;
using FlowBlox.Core.Runner.Contracts;
using Native = FlowBlox.UICore.Avalonia.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeProjectOutputsAsync(Action<bool, string> check, string directory)
    {
        const string content = "first line\nsecond line";
        var view = new Native.ProjectOutputsView();
        var host = new Window { Width = 900, Height = 600, Content = view };
        host.Show(_window);
        try
        {
            view.SetOutputs(new Dictionary<string, List<ProjectOutputDatasetDto>>
            {
                ["Single"] = [new() { Values = new() { ["Text"] = content, ["Count"] = 0 } }],
                ["Rows"] =
                [
                    new() { Values = new() { ["Text"] = content, ["Count"] = 0 } },
                    new() { Values = new() { ["Text"] = "other", ["Count"] = 2 } }
                ],
                ["Empty"] = []
            });
            await WaitNativePropertyAsync(() => view.GetVisualDescendants().OfType<TextBox>().Any());
            var fields = view.FindControl<StackPanel>("ResultFields").Children.OfType<TextBox>().ToArray();
            check(view.FindControl<ScrollViewer>("SingleResult").IsVisible && fields.Length == 2 &&
                  fields.All(field => field.IsReadOnly) && fields[0].Text == content && fields[1].Text == "0",
                "A single native output preserves multiline and zero values in selectable read-only field editors");
            view.FindControl<ListBox>("OutputNames").SelectedItem = "Rows";
            var grid = view.FindControl<DataGrid>("ResultsGrid");
            await WaitNativePropertyAsync(() => grid.IsEffectivelyVisible &&
                grid.GetVisualDescendants().OfType<Button>().Any(button => button.IsEffectivelyVisible));
            check(grid.IsReadOnly && grid.Columns.Count == 2 && ((DataView)grid.ItemsSource).Count == 2 &&
                  !view.FindControl<ScrollViewer>("SingleResult").IsVisible,
                "Switching output groups replaces single fields with a read-only dynamic dataset grid");
            var contentButton = grid.GetVisualDescendants().OfType<DataGridCell>()
                .Where(cell => cell.IsEffectivelyVisible && cell.DataContext is DataRowView row && (string)row[0] == content)
                .SelectMany(cell => cell.GetVisualDescendants().OfType<Button>()).First();
            InvokeOptionsButton(contentButton);
            var editor = (Native.EditContentView)await WaitForOptionsChildAsync(host);
            check(editor.Owner == host && editor.ViewModel.IsReadOnly && editor.ContentText == content &&
                  !editor.FindControl<Button>("SaveButton").IsVisible,
                "An output cell opens the full original content in an owned read-only native editor");
            ClickOptionsButton(editor, "BackButton");
            await WaitNativePropertyAsync(() => !editor.IsVisible);
            await Task.Delay(100);
            host.UpdateLayout();
            SaveNativeOptionsImage(host, Path.Combine(directory, "native-project-outputs.png"));
            view.FindControl<ListBox>("OutputNames").SelectedItem = "Empty";
            check(view.FindControl<FlowBlox.UICore.Avalonia.Controls.EmptyState>("EmptyHint").IsVisible && !grid.IsVisible &&
                  !view.FindControl<ScrollViewer>("SingleResult").IsVisible,
                "An empty output group clears previous result presentation and displays the shared empty text");
            await Task.Delay(100);
            host.UpdateLayout();
            SaveNativeOptionsImage(host, Path.Combine(directory, "native-project-outputs-empty.png"));
            view.SetOutputs(null);
            check(view.FindControl<ListBox>("OutputNames").ItemCount == 0 && grid.Columns.Count == 0,
                "Resetting native outputs clears group selection and generated columns");
        }
        finally
        {
            foreach (var child in host.OwnedWindows.ToArray())
                child.Close(false);
            host.Close();
        }
    }
}
