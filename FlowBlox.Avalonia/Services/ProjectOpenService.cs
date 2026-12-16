using System;
using System.Threading.Tasks;
using FlowBlox.Core.Models.Project.Launcher;

namespace FlowBlox.AvaloniaDesktop.Services;

internal sealed class ProjectOpenService
{
    private readonly ProjectOpenSelectionService _selection;
    private readonly Func<bool> _canOpenProject;

    public ProjectOpenService(ProjectOpenSelectionService selection, Func<bool> canOpenProject = null)
    {
        _selection = selection;
        _canOpenProject = canOpenProject ?? (() => true);
    }

    /// <summary>
    /// Raised after final source selection and immediately before loading. Handlers complete synchronously;
    /// canceled selections never raise this event.
    /// </summary>
    public event EventHandler<ProjectOpeningEventArgs> BeforeOpen;

    public async Task<bool> OpenAsync(ProjectShortcut project, Func<ProjectShortcut, Task<bool>> openProject)
    {
        ArgumentNullException.ThrowIfNull(openProject);
        if (!_canOpenProject())
            return false;

        var selectedProject = await _selection.ResolveAsync(project);
        if (selectedProject == null || !_canOpenProject())
            return false;

        BeforeOpen?.Invoke(this, new ProjectOpeningEventArgs(selectedProject));
        return await openProject(selectedProject);
    }
}
