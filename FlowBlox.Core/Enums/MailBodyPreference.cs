using System.ComponentModel.DataAnnotations;

namespace FlowBlox.Core.Enums;

public enum MailBodyPreference
{
    [Display(Name = "MailBodyPreference_PlainText", ResourceType = typeof(FlowBloxTexts))]
    PlainText,

    [Display(Name = "MailBodyPreference_Html", ResourceType = typeof(FlowBloxTexts))]
    Html
}
