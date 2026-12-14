using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Avalonia.Controls;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckWorkspaceSurfacesAsync(Action<bool, string> check, string directory)
    {
        await CheckSpeechAvailabilityMenuAsync(check);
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
            var panel = _window.Panels().Single(item => item.GetType().Name == name);
            _window.ActivatePanel(panel);
            for (var attempt = 0; attempt < 30; attempt++)
            {
                _window.UpdateLayout();
                await Task.Delay(50);
                if (panel.Handle != IntPtr.Zero && panel.WpfContent.IsLoaded && panel.WpfContent.ActualWidth > 0)
                    break;
            }

            var content = panel.WpfContent;
            check(panel.Handle != IntPtr.Zero && content.IsLoaded && content.ActualWidth > 0 && content.ActualHeight > 0,
                name + " is loaded in its native desktop host");
            if (name == "AIAssistantView")
                await CheckAssistantContextUsageAsync(content, check, directory);
            content.UpdateLayout();
            var width = Math.Max(1, (int)content.ActualWidth);
            var height = Math.Max(1, (int)content.ActualHeight);
            var image = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            image.Render(content);
            var pixels = new byte[4];
            var opaqueWhiteEdges = true;
            var corners = new[]
            {
                new Point(0, 0),
                new Point(width - 1, 0),
                new Point(0, height - 1),
                new Point(width - 1, height - 1)
            };
            foreach (var point in corners)
            {
                image.CopyPixels(new Int32Rect((int)point.X, (int)point.Y, 1, 1), pixels, 4, 0);
                opaqueWhiteEdges &= pixels.All(channel => channel == 255);
            }
            check(opaqueWhiteEdges, name + " paints opaque white outer margins over the dark host");

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using var output = File.Create(Path.Combine(directory, name + "-white-content.png"));
            encoder.Save(output);
        }
    }
}
