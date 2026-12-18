using System;
using Avalonia.Controls;

namespace FlowBlox.AvaloniaDesktop;

public partial class SplashWindow : Window
{
    private bool _finished;
    public SplashWindow()
    {
        InitializeComponent();
        RefreshTagline();
        Closing += (_, args) => args.Cancel = !_finished;
        Quit.Click += (_, _) => Complete();
    }

    internal void RefreshTagline() => Status.Text = UICore.Resources.SplashWindow.Tagline;

    public void Complete() { _finished = true; Close(); }
    public void ShowError(Exception error)
    {
        Height = 360;
        Progress.IsVisible = false;
        Status.Text = string.Format(UICore.Resources.SplashWindow.Error, error.Message);
        Quit.IsVisible = true;
    }
}
