using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using FlowBlox.AvaloniaDesktop.Docking;

namespace FlowBlox.AppWindow.Contents;

/// <summary>
/// Owns native panel content for the lifetime of a workspace, including dock reparenting.
/// </summary>
public class NativePanel : ContentControl, IWorkspacePanel
{
    public string Text { get; set; }
    public Control View => this;
    public bool IsDisposed { get; private set; }

    public NativePanel()
    {
        HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
        VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Stretch;
    }

    public void Activate() => AppWindow.Instance.ActivatePanel(this);

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        AppWindow.Instance.NotifyHostedPanelFocused(this);
    }

    protected void Dispatch(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            if (!IsDisposed)
                action();
        }
        else
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!IsDisposed)
                    action();
            });
        }
    }

    public void Dispose()
    {
        if (IsDisposed)
            return;

        IsDisposed = true;
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (Content is IDisposable disposable)
            disposable.Dispose();

        Content = null;
    }
}
