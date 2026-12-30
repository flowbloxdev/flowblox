using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.Views;

/// <summary>
/// Uses the same content surface in inspection mode, including copy/export/formatting.
/// </summary>
public sealed class DisplayContentView : EditContentView
{
    public DisplayContentView(string contentText) : base(contentText, isReadOnly: true)
    {
        Title = DisplayContentTexts.Get("Window_Title");
    }
}
