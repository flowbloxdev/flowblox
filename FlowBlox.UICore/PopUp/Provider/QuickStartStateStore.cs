using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Util;

namespace FlowBlox.UICore.PopUp.Provider;

internal sealed class QuickStartStateStore
{
    public bool IsCompleted(string completionOptionKey)
    {
        return !string.IsNullOrWhiteSpace(completionOptionKey) &&
            FlowBloxOptions.GetOptionInstance().GetOption(completionOptionKey)?.GetValueBoolean() == true;
    }

    public void SetCompleted(string completionOptionKey, bool completed)
    {
        if (string.IsNullOrWhiteSpace(completionOptionKey))
            return;

        var options = FlowBloxOptions.GetOptionInstance();
        var option = options.GetOption(completionOptionKey);
        if (option == null)
        {
            option = new OptionElement(
                completionOptionKey,
                bool.FalseString,
                "Tracks whether this component guidance has been completed.",
                OptionElement.OptionType.Boolean);
            options.OptionCollection[completionOptionKey] = option;
        }
        else if (option.GetValueBoolean() == completed)
        {
            return;
        }

        option.Value = completed.ToString();
        options.Save();
    }
}
