using System.Text.RegularExpressions;
using FlowBlox.UICore.Provider;
using FlowBlox.UICore.Shared.Commands;
using FlowBlox.UICore.Shared.Models;
using SkiaSharp;

namespace FlowBlox.UICore.Shared.Provider;

public sealed class WorkspaceActionsProvider : UIActionsProviderBase<WorkspaceAction>
{
    protected override WorkspaceAction CreateItem(string displayName, string description, EventHandler clickHandler, bool enabled, SKImage icon16)
    {
        var label = Regex.Replace(displayName ?? string.Empty, @"&(?=\w)", string.Empty);
        return new WorkspaceAction
        {
            DisplayName = label,
            ToolTip = string.IsNullOrWhiteSpace(description) ? label : description,
            IsEnabled = enabled,
            Icon = icon16,
            Command = new RelayCommand(() => clickHandler.Invoke(null, EventArgs.Empty), () => enabled)
        };
    }
}
