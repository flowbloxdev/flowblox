using System.ComponentModel.DataAnnotations;

namespace FlowBlox.Core.Enums;

public enum NonHtmlBehavior
{
    [Display(Name = "NonHtmlBehavior_KeepOriginal", ResourceType = typeof(FlowBloxTexts))]
    KeepOriginal,

    [Display(Name = "NonHtmlBehavior_ReturnEmpty", ResourceType = typeof(FlowBloxTexts))]
    ReturnEmpty
}
