using Avalonia;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util.Projects.SubFlows;
using FlowBlox.UICore.SubFlows;
using System;
using System.Threading.Tasks;
using FlowBlox.AvaloniaDesktop.Interop.Wpf;

namespace FlowBlox.AppWindow.Contents;

public sealed class SubFlowsPanel : WpfPanel
{
    private readonly SubFlowView _view;
    internal SubFlowView View => _view;

    public SubFlowsPanel(Func<SubFlowProject, Task> openProject)
    {
        Text = SubFlowNodeViewModel.Text("Title");
        Name = Text;
        _view = new SubFlowView
        {
            CanLoad = () => IsEffectivelyVisible && IsHandleCreated,
            OpenProject = openProject,
            ShowWindow = window => WpfDialogHost.ShowDialog(window, AppWindow.Instance)
        };
        Child = _view;
        EffectiveViewportChanged += (_, _) => { if (IsEffectivelyVisible) _ = _view.EnsureLoadedAsync(); };
        _view.SetProject(FlowBloxProjectManager.Instance.ActiveProject);
        FlowBloxProjectManager.Instance.ProjectChanged += ProjectChanged;
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        _ = _view.EnsureLoadedAsync();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty && IsVisible && _view != null)
            _ = _view.EnsureLoadedAsync();
    }

    private void ProjectChanged(object sender, ProjectChangedEventArgs e)
    {
        if (InvokeRequired)
            BeginInvoke(new Action(() => _view.SetProject(e.NewProject)));
        else
            _view.SetProject(e.NewProject);
    }

    protected override void Dispose(bool disposing)
    {
        FlowBloxProjectManager.Instance.ProjectChanged -= ProjectChanged;
        _view.SetProject(null);
        base.Dispose(disposing);
    }
}
