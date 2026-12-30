using FlowBlox.Core.Util;

namespace FlowBlox.UICore.PopUp.Provider;

/// <summary>
/// Portable guidance content; manual Quick Starts have no completion option.
/// </summary>
public sealed class ComponentPopupContent
{
    public ComponentPopupContent(string title, IReadOnlyList<ComponentPopupItem> items, string completionOptionKey = null)
    {
        Title = title;
        Items = items;
        CompletionOptionKey = completionOptionKey;
    }

    public string Title { get; }
    public IReadOnlyList<ComponentPopupItem> Items { get; }
    public string CompletionOptionKey { get; }

    public void Complete()
    {
        if (string.IsNullOrEmpty(CompletionOptionKey))
            return;

        var options = FlowBloxOptions.GetOptionInstance();
        var option = options.GetOption(CompletionOptionKey);
        if (option != null && !option.GetValueBoolean())
        {
            option.Value = bool.TrueString;
            options.Save();
        }
    }
}
