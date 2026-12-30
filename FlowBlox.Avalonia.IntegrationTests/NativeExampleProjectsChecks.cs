using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using FlowBlox.UICore.ViewModels;
using Native = FlowBlox.UICore.Avalonia.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeExampleProjectsAsync(Action<bool, string> check, string directory)
    {
        var window = new Native.ExampleProjectsWindow(loadProjects: false);
        var completion = window.ShowDialog<bool>(_window);
        try
        {
            check(!window.FindControl<Button>("OpenButton").IsEffectivelyEnabled,
                "Native example projects keep Open disabled until a card is selected");
            var file = Path.Combine(directory, "synthetic-example.fbprj");
            var item = new ExampleProjectItem("Synthetic example", "Example description", DateTime.Today, file);
            window.ViewModel.Projects.Add(item);
            window.FindControl<ListBox>("ProjectsList").SelectedItem = item;
            window.UpdateLayout();
            InvokeOptionsButton(window.FindControl<Button>("OpenButton"));
            check(await completion && window.Tag as string == file,
                "Native example selection returns the exact selected project path through the original result contract");
        }
        finally
        {
            if (window.IsVisible)
                window.Close(false);
        }
        window = new Native.ExampleProjectsWindow(loadProjects: false);
        completion = window.ShowDialog<bool>(_window);
        InvokeOptionsButton(window.FindControl<Button>("BackButton"));
        check(!await completion && window.Tag == null,
            "Native example Back closes without selecting or opening a project");
    }
}
