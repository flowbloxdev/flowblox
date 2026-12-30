using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.Models;

namespace FlowBlox.UICore.Avalonia.Views;

/// <summary>
/// Shared log-level presentation; semantic icons and colors live in the central theme.
/// </summary>
public sealed class RuntimeLogLevelTemplate : IDataTemplate
{
    public bool Match(object? data) => data is RuntimeLog;

    public Control? Build(object? data)
    {
        if (data is not RuntimeLog log)
            return null;

        var text = new TextBlock { Text = log.LogLevel.ToString(), VerticalAlignment = VerticalAlignment.Center };
        text.Classes.Add("log-level");
        text.Classes.Add(log.LogLevel.ToString().ToLowerInvariant());
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            Children = { ActionImage.Create($"FlowBlox.Image.Log{log.LogLevel}"), text }
        };
    }
}
