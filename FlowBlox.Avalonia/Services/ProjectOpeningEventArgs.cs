using System;
using FlowBlox.Core.Models.Project.Launcher;

namespace FlowBlox.AvaloniaDesktop.Services;

internal sealed class ProjectOpeningEventArgs : EventArgs
{
    public ProjectOpeningEventArgs(ProjectShortcut project)
    {
        Project = project;
    }

    public ProjectShortcut Project { get; }
}
