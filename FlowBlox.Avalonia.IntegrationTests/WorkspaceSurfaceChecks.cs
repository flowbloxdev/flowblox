using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckWorkspaceSurfacesAsync(Action<bool, string> check, string directory)
    {
        var loading = _window.FindControl<Border>("LoadingOverlay");
        _window.FindControl<TextBlock>("LoadingText").Text = "Loading project...";
        loading.IsVisible = true;
        try
        {
            await Task.Delay(150);
            using var screenshot = CaptureDesktopWindow();
            screenshot.Save(Path.Combine(directory, "loading-without-card.png"));
        }
        finally
        {
            loading.IsVisible = false;
        }

        var project = new FlowBloxProject { ProjectName = "Workspace surface preview" };
        _window.SetProjectFile(Path.Combine(directory, "surface-preview.fbprj"));
        FlowBloxProjectManager.Instance.ActiveProject = project;
        _window.AfterProjectFullyInitialized();
        _window.UpdateUI();
        var names = new[]
        {
            "ComponentLibraryView",
            "ManagedObjectsView",
            "FieldView",
            "AIAssistantView",
            "ProblemsView",
            "TestView"
        };
        foreach (var name in names)
        {
            var panel = _window.Panels().OfType<FlowBlox.AppWindow.Contents.NativePanel>()
                .Single(item => item.GetType().Name == name);
            await ActivateNativePanelAsync<Control>(panel);
            check(panel.Bounds.Width > 0 && panel.Bounds.Height > 0, name + " is loaded as native Avalonia content");
            SaveNativeControlImage(panel, Path.Combine(directory, name + "-white-content.png"));
        }
    }
}
