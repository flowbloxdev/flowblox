using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using FlowBlox.AppWindow.Contents;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task<TView> ActivateNativePanelAsync<TView>(NativePanel panel) where TView : Control
    {
        _window.ActivatePanel(panel);
        var view = (TView)panel.Content;
        for (var attempt = 0; attempt < 40; attempt++)
        {
            _window.UpdateLayout();
            if (view.IsLoaded && view.IsEffectivelyVisible && view.Bounds.Width > 0 && view.Bounds.Height > 0)
                return view;
            await Task.Delay(50);
        }
        throw new InvalidOperationException($"Native panel {panel.GetType().Name} was not arranged by the real Dock host.");
    }
}
