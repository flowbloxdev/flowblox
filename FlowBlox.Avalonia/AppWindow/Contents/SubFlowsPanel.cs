using Avalonia;
using FlowBlox.Core.Provider.Project;
using FlowBlox.UICore.SubFlows;
using System;
using System.Threading.Tasks;
using Avalonia.VisualTree;
using NativeSubFlowView = FlowBlox.UICore.Avalonia.Views.SubFlowView;

namespace FlowBlox.AppWindow.Contents;

public sealed class SubFlowsPanel : NativePanel
{
    private readonly NativeSubFlowView _view;

    public SubFlowsPanel(Func<SubFlowProject, Task> openProject)
    {
        Text = SubFlowNodeViewModel.Text("Title");
        Name = Text;
        _view = new NativeSubFlowView
        {
            CanLoad = () => IsEffectivelyVisible && Avalonia.Controls.TopLevel.GetTopLevel(this) != null,
            OpenProject = openProject,
            ShowDescription = async description => await FlowBlox.AvaloniaDesktop.Services.NativeDialogHost.ShowAsync(new FlowBlox.UICore.Avalonia.Views.EditContentView(description, isReadOnly: true)),
            ShowNotice = async project => await FlowBlox.AvaloniaDesktop.Services.NativeDialogHost.ShowAsync(new FlowBlox.UICore.Avalonia.Views.ProjectNoticeWindow(project))
        };
        Content = _view;
        EffectiveViewportChanged += (_, _) => { if (IsEffectivelyVisible) _ = _view.EnsureLoadedAsync(); };
        _view.SetProject(FlowBloxProjectManager.Instance.ActiveProject);
        FlowBloxProjectManager.Instance.ProjectChanged += ProjectChanged;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty && IsVisible && _view != null)
            _ = _view.EnsureLoadedAsync();
    }

    private void ProjectChanged(object sender, ProjectChangedEventArgs e)
    {
        Dispatch(() => _view.SetProject(e.NewProject));
    }

    protected override void Dispose(bool disposing)
    {
        FlowBloxProjectManager.Instance.ProjectChanged -= ProjectChanged;
        _view.SetProject(null);
        base.Dispose(disposing);
    }
}
