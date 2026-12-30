using System.Windows.Input;
using SkiaSharp;

namespace FlowBlox.UICore.Shared.Models;

public sealed class WorkspaceAction
{
    public string DisplayName { get; init; }
    public string ToolTip { get; init; }
    public ICommand Command { get; init; }
    public bool IsEnabled { get; init; }
    public SKImage Icon { get; init; }
}
