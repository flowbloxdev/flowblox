using System;
using Avalonia.Controls;

namespace FlowBlox.AvaloniaDesktop.Docking;

/// <summary>
/// Live panel metadata used by Dock independently of the content's UI framework.
/// </summary>
public interface IWorkspacePanel : IDisposable
{
    string Text { get; set; }
    Control View { get; }
}
