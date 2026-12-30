using System;
using Avalonia.Controls;

namespace FlowBlox.AvaloniaDesktop;

public partial class SplashWindow : Window
{
    private bool _finished;
    public SplashWindow()
    {
        InitializeComponent();
        Status.Text = FlowBlox.Core.Util.Resources.FlowBloxResourceUtil.GetLocalizedString("Tagline", typeof(FlowBlox.UICore.Shared.Resources.SplashTexts));
        Closing += (_, args) => args.Cancel = !_finished;
        Quit.Click += (_, _) => Complete();
    }
    public void Complete() { _finished = true; Close(); }
    public void ShowError(Exception error)
    {
        Height = 360;
        Progress.IsVisible = false;
        Status.Text = string.Format(FlowBlox.Core.Util.Resources.FlowBloxResourceUtil.GetLocalizedString("Error", typeof(FlowBlox.UICore.Shared.Resources.SplashTexts)), error.Message);
        Quit.IsVisible = true;
    }
}
